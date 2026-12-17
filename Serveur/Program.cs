using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Atinox.Commun;
using Atinox.Serveur;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(options => options.ServiceName = "AtinoxPointage");
var local = builder.Configuration.GetValue("Local", false);
var racine = builder.Configuration["Dossier"] ?? Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Atinox");
var prive = Path.Combine(racine, "Donnees");
Directory.CreateDirectory(prive);
var certificat = Certificat(prive, racine);
var port = builder.Configuration.GetValue("Port", 47931);
builder.WebHost.UseSetting(WebHostDefaults.SuppressStatusMessagesKey, "true");
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 16 * 1024;
    options.Listen(local ? IPAddress.Loopback : IPAddress.Any, port, listener =>
    {
        listener.Protocols = HttpProtocols.Http1;
        listener.UseHttps(certificat);
    });
});

var db = new Base(Path.Combine(prive, "pointages.sqlite3"));
db.Initialiser();
var sessions = new ConcurrentDictionary<string, (string Compte, DateTimeOffset Expiration)>();
var tentatives = new ConcurrentDictionary<string, (int Nombre, long Fenetre)>();
var app = builder.Build();
app.Use(async (contexte, suivant) =>
{
    contexte.Response.Headers.CacheControl = "no-store";
    if (contexte.Request.Headers.ContainsKey("Origin"))
    {
        contexte.Response.StatusCode = 403;
        return;
    }
    try
    {
        await suivant(contexte);
    }
    catch (RequeteInvalide erreur)
    {
        contexte.Response.StatusCode = erreur.Statut;
        await contexte.Response.WriteAsJsonAsync(new Erreur(erreur.Message));
    }
});

app.MapGet("/api/initialisation", () => new Initialisation(db.Configure()));
app.MapPost("/api/initialisation", (HttpContext contexte, CreationComptes saisie) =>
{
    if (!AdresseLocale(contexte))
        throw new RequeteInvalide("Effectue cette configuration sur le PC de la secrétaire.", 403);
    db.CreerComptes(saisie);
    return Results.NoContent();
});
app.MapPost("/api/session", (HttpContext contexte, Identifiants saisie) =>
{
    var adresse = contexte.Connection.RemoteIpAddress?.ToString() ?? "inconnue";
    var fenetre = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
    foreach (var entree in tentatives.Where(p => p.Value.Fenetre < fenetre))
        tentatives.TryRemove(entree);
    var tentative = tentatives.AddOrUpdate(adresse, (1, fenetre), (_, precedente) =>
        precedente.Fenetre == fenetre ? (precedente.Nombre + 1, fenetre) : (1, fenetre));
    if (tentative.Nombre > 12)
        throw new RequeteInvalide("Trop de tentatives. Réessaie dans une minute.", 429);
    if (!db.Authentifier(saisie.Compte, saisie.MotDePasse))
        throw new RequeteInvalide("Compte ou mot de passe incorrect.", 401);
    tentatives.TryRemove(adresse, out _);
    var maintenant = DateTimeOffset.UtcNow;
    foreach (var entree in sessions.Where(p => p.Value.Expiration <= maintenant))
        sessions.TryRemove(entree);
    var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    sessions[jeton] = (saisie.Compte, maintenant.AddHours(12));
    return new Session(jeton, saisie.Compte);
});
app.MapDelete("/api/session", (HttpContext contexte) =>
{
    Autoriser(contexte);
    sessions.TryRemove(Jeton(contexte), out _);
    return Results.NoContent();
});
app.MapGet("/api/tableau", (HttpContext contexte) => db.Tableau(Autoriser(contexte) == "admin"));
app.MapPost("/api/pointage/{id:int}/{action}", (HttpContext contexte, int id, string action) =>
{
    if (Autoriser(contexte) != "secretaire")
        throw new RequeteInvalide("Le pointage est réservé au compte de la secrétaire.", 403);
    if (!AdresseLocale(contexte))
        throw new RequeteInvalide("Le pointage se fait sur le PC de la secrétaire.", 403);
    if (action is not ("entree" or "sortie")) return Results.NotFound();
    db.Pointer(id, action == "entree");
    return Results.NoContent();
});
app.MapGet("/api/pause", (HttpContext contexte) =>
{
    Autoriser(contexte, admin: true);
    return db.Reglages();
});
app.MapPut("/api/pause", (HttpContext contexte, Pause pause) =>
{
    Autoriser(contexte, admin: true);
    db.ModifierPause(pause);
    return Results.NoContent();
});
app.MapPost("/api/employes", (HttpContext contexte, FicheEmploye fiche) =>
{
    Autoriser(contexte, admin: true);
    db.EnregistrerEmploye(null, fiche);
    return Results.NoContent();
});
app.MapPut("/api/employes/{id:int}", (HttpContext contexte, int id, FicheEmploye fiche) =>
{
    Autoriser(contexte, admin: true);
    db.EnregistrerEmploye(id, fiche);
    return Results.NoContent();
});
app.MapPost("/api/employes/{id:int}/retrait", (HttpContext contexte, int id) =>
{
    Autoriser(contexte, admin: true);
    return db.RetirerEmploye(id);
});
app.MapPost("/api/employes/{id:int}/reintegration", (HttpContext contexte, int id) =>
{
    Autoriser(contexte, admin: true);
    db.ReintegrerEmploye(id);
    return Results.NoContent();
});
app.MapGet("/api/corrections", (HttpContext contexte) =>
{
    Autoriser(contexte, admin: true);
    return db.Journal();
});
app.MapGet("/api/rapport", (HttpContext contexte, string? mois) =>
{
    Autoriser(contexte, admin: true);
    return db.RapportMensuel(mois);
});
app.MapGet("/api/pointage/{id:int}", (HttpContext contexte, int id) =>
{
    Autoriser(contexte, admin: true);
    return db.Detail(id);
});
app.MapPut("/api/pointage/{id:int}", (HttpContext contexte, int id, Correction correction) =>
{
    Autoriser(contexte, admin: true);
    db.Corriger(id, correction);
    return Results.NoContent();
});
app.MapGet("/api/connexion", (HttpContext contexte) =>
{
    Autoriser(contexte, admin: true);
    var adresses = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(carte => carte.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
        .SelectMany(carte => carte.GetIPProperties().UnicastAddresses)
        .Select(info => info.Address)
        .Where(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
        .Select(ip => $"{ip}:{port}").Distinct().ToArray();
    return new ConnexionBureau(adresses, certificat.GetCertHashString(HashAlgorithmName.SHA256));
});
app.Run();

string Autoriser(HttpContext contexte, bool admin = false)
{
    if (!sessions.TryGetValue(Jeton(contexte), out var session) || session.Expiration <= DateTimeOffset.UtcNow)
        throw new RequeteInvalide("Connecte-toi pour continuer.", 401);
    if (admin && session.Compte != "admin")
        throw new RequeteInvalide("Cette action est réservée à l’administrateur.", 403);
    return session.Compte;
}

static string Jeton(HttpContext contexte)
{
    const string prefixe = "Bearer ";
    var valeur = contexte.Request.Headers.Authorization.ToString();
    return valeur.StartsWith(prefixe, StringComparison.Ordinal) ? valeur[prefixe.Length..] : "";
}

static bool AdresseLocale(HttpContext contexte) =>
    contexte.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);

static X509Certificate2 Certificat(string dossierPrive, string dossierPublic)
{
    var chemin = Path.Combine(dossierPrive, "identite.pfx");
    if (!File.Exists(chemin))
    {
        using var rsa = RSA.Create(3072);
        var demande = new CertificateRequest("CN=Atinox Pointage", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        demande.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        demande.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        demande.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection
        {
            new("1.3.6.1.5.5.7.3.1")
        }, false));
        using var source = demande.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(12));
        var temporaire = chemin + ".tmp";
        File.WriteAllBytes(temporaire, source.Export(X509ContentType.Pfx));
        File.Move(temporaire, chemin, overwrite: true);
    }
    var certificat = new X509Certificate2(chemin);
    File.WriteAllBytes(Path.Combine(dossierPublic, "hote.cer"), certificat.Export(X509ContentType.Cert));
    return certificat;
}
