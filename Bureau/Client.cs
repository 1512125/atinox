using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed record AdresseHote(string Adresse, string Code)
{
    public static readonly string Dossier = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Atinox");
    private static readonly string Preferences = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atinox", "connexion.json");

    public static AdresseHote? Lire()
    {
        var certificat = Path.Combine(Dossier, "hote.cer");
        if (File.Exists(certificat))
            return new AdresseHote("127.0.0.1:47931", Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(certificat))));
        return File.Exists(Preferences)
            ? JsonSerializer.Deserialize<AdresseHote>(File.ReadAllText(Preferences))
            : null;
    }

    public void Garder()
    {
        var dossier = Path.GetDirectoryName(Preferences)!;
        Directory.CreateDirectory(dossier);
        File.WriteAllText(Preferences, JsonSerializer.Serialize(this));
    }
}

internal sealed class HoteInjoignable(string message) : InvalidOperationException(message);

internal sealed class ApiException(string message, HttpStatusCode statut) : Exception(message)
{
    public HttpStatusCode Statut { get; } = statut;
}

internal sealed class Client : IDisposable
{
    private readonly HttpClient http;
    public string? Compte { get; private set; }

    public Client(AdresseHote hote)
    {
        var texte = hote.Adresse.Trim();
        if (!Uri.TryCreate("https://" + texte, UriKind.Absolute, out var uri) ||
            uri.Port == 443 || uri.AbsolutePath != "/" || uri.Query.Length > 0 ||
            uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
            throw new InvalidOperationException("Indique l’adresse et le port du PC hôte, par exemple 192.168.1.20:47931.");
        var code = hote.Code.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();
        if (code.Length != 64 || !code.All(Uri.IsHexDigit))
            throw new InvalidOperationException("Copie le code de connexion affiché dans les réglages du PC hôte.");

        var transport = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ServerCertificateCustomValidationCallback = (_, certificat, _, _) =>
                certificat is not null && DateTime.UtcNow >= certificat.NotBefore.ToUniversalTime() &&
                DateTime.UtcNow <= certificat.NotAfter.ToUniversalTime() &&
                CryptographicOperations.FixedTimeEquals(certificat.GetCertHash(HashAlgorithmName.SHA256),
                    Convert.FromHexString(code))
        };
        http = new HttpClient(transport) { BaseAddress = uri, Timeout = TimeSpan.FromSeconds(7) };
    }

    public async Task Connecter(Identifiants identifiants)
    {
        var session = await Recevoir<Session>(HttpMethod.Post, "session", identifiants);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Jeton);
        Compte = session.Compte;
    }

    public Task<T> Lire<T>(string chemin) => Recevoir<T>(HttpMethod.Get, chemin);

    public async Task Envoyer(HttpMethod methode, string chemin, object? donnee = null)
    {
        using var resultat = await Requete(methode, chemin, donnee);
    }

    public async Task<T> Recevoir<T>(HttpMethod methode, string chemin, object? donnee = null)
    {
        using var resultat = await Requete(methode, chemin, donnee);
        return (await resultat.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<HttpResponseMessage> Requete(HttpMethod methode, string chemin, object? donnee)
    {
        using var requete = new HttpRequestMessage(methode, "api/" + chemin);
        if (donnee is not null) requete.Content = JsonContent.Create(donnee);
        HttpResponseMessage reponse;
        try
        {
            reponse = await http.SendAsync(requete);
        }
        catch (HttpRequestException erreur) when (erreur.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            throw new InvalidOperationException("Connexion non vérifiée. Vérifie le code et l’adresse du PC hôte.");
        }
        catch (Exception erreur) when (erreur is HttpRequestException or TaskCanceledException)
        {
            throw new HoteInjoignable("PC hôte indisponible. Vérifie qu’il est allumé et connecté au réseau du bureau.");
        }
        if (reponse.IsSuccessStatusCode) return reponse;
        using (reponse)
        {
            Erreur? erreur = null;
            try { erreur = await reponse.Content.ReadFromJsonAsync<Erreur>(); }
            catch (Exception e) when (e is JsonException or NotSupportedException) { }
            throw new ApiException(erreur?.Message ?? "Le serveur n’a pas pu traiter la demande. Réessaie.", reponse.StatusCode);
        }
    }

    public void Dispose() => http.Dispose();
}
