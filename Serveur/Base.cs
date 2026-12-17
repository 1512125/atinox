using System.Globalization;
using System.Security.Cryptography;
using Atinox.Commun;
using Microsoft.Data.Sqlite;

namespace Atinox.Serveur;

internal sealed class Base(string chemin)
{
    private readonly string connexion = new SqliteConnectionStringBuilder
    {
        DataSource = chemin, ForeignKeys = true, DefaultTimeout = 8
    }.ToString();

    public SqliteConnection Ouvrir()
    {
        var db = new SqliteConnection(connexion);
        db.Open();
        return db;
    }

    public void Initialiser()
    {
        using var db = Ouvrir();
        using var creation = Commande(db, null, """
            CREATE TABLE IF NOT EXISTS comptes (
                compte TEXT PRIMARY KEY, sel BLOB NOT NULL, empreinte BLOB NOT NULL
            );
            CREATE TABLE IF NOT EXISTS reglages (
                id INTEGER PRIMARY KEY CHECK (id = 1), debut TEXT NOT NULL, minutes INTEGER NOT NULL
            );
            INSERT OR IGNORE INTO reglages VALUES (1, '12:00', 60);
            CREATE TABLE IF NOT EXISTS employes (
                id INTEGER PRIMARY KEY, nom TEXT NOT NULL, role TEXT NOT NULL,
                telephone TEXT NOT NULL, taux INTEGER NOT NULL CHECK (taux >= 0)
            );
            CREATE TABLE IF NOT EXISTS pointages (
                id INTEGER PRIMARY KEY, employe INTEGER NOT NULL REFERENCES employes(id),
                entree INTEGER NOT NULL, sortie INTEGER, taux INTEGER NOT NULL,
                debut_pause TEXT NOT NULL, minutes_pause INTEGER NOT NULL,
                version INTEGER NOT NULL DEFAULT 1 CHECK (version >= 1),
                CHECK (sortie IS NULL OR sortie > entree)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS un_pointage_en_cours ON pointages(employe) WHERE sortie IS NULL;
            CREATE INDEX IF NOT EXISTS pointages_employe ON pointages(employe, entree);
            CREATE TABLE IF NOT EXISTS corrections (
                id INTEGER PRIMARY KEY, pointage INTEGER NOT NULL REFERENCES pointages(id),
                date INTEGER NOT NULL, avant_entree INTEGER NOT NULL, avant_sortie INTEGER,
                apres_entree INTEGER NOT NULL, apres_sortie INTEGER, motif TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS corrections_pointage ON corrections(pointage, id);
            """);
        creation.ExecuteNonQuery();
        using var colonnes = Commande(db, null, "SELECT COUNT(*) FROM pragma_table_info('employes') WHERE name='archive'");
        if ((long)colonnes.ExecuteScalar()! == 0)
        {
            using var migration = Commande(db, null,
                "ALTER TABLE employes ADD COLUMN archive INTEGER NOT NULL DEFAULT 0 CHECK (archive IN (0, 1))");
            migration.ExecuteNonQuery();
        }
    }

    public bool Configure()
    {
        using var db = Ouvrir();
        return Configure(db, null);
    }

    public void CreerComptes(CreationComptes saisie)
    {
        ValiderMotDePasse(saisie.Admin);
        ValiderMotDePasse(saisie.Secretaire);
        if (saisie.Admin == saisie.Secretaire)
            throw new RequeteInvalide("Utilise deux mots de passe différents.");
        var admin = DeriverCompte(saisie.Admin);
        var secretaire = DeriverCompte(saisie.Secretaire);
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction();
        if (Configure(db, transaction))
            throw new RequeteInvalide("Les comptes ont déjà été créés.", 409);
        using var creation = Commande(db, transaction,
            "INSERT INTO comptes VALUES ('admin', $as, $ah), ('secretaire', $ss, $sh)",
            ("$as", admin.Sel), ("$ah", admin.Empreinte), ("$ss", secretaire.Sel), ("$sh", secretaire.Empreinte));
        creation.ExecuteNonQuery();
        transaction.Commit();
    }

    public bool Authentifier(string? compte, string? motDePasse)
    {
        if (motDePasse is null or { Length: > 128 }) return false;
        using var db = Ouvrir();
        using var commande = Commande(db, null, "SELECT sel, empreinte FROM comptes WHERE compte=$compte",
            ("$compte", compte));
        using var lecture = commande.ExecuteReader();
        if (!lecture.Read()) return false;
        return CryptographicOperations.FixedTimeEquals(
            Deriver(motDePasse, (byte[])lecture[0]), (byte[])lecture[1]);
    }

    public Pause Reglages()
    {
        using var db = Ouvrir();
        return Reglages(db, null);
    }

    public void ModifierPause(Pause pause)
    {
        var debut = Temps.HeurePause(pause.Debut);
        if (pause.Minutes is < 1 or > 240 || debut.AddMinutes(pause.Minutes) <= debut)
            throw new RequeteInvalide("La pause doit durer de 1 à 240 min et se terminer avant minuit.");
        using var db = Ouvrir();
        using var commande = Commande(db, null, "UPDATE reglages SET debut=$debut, minutes=$minutes WHERE id=1",
            ("$debut", pause.Debut), ("$minutes", pause.Minutes));
        commande.ExecuteNonQuery();
    }

    public void EnregistrerEmploye(int? id, FicheEmploye fiche)
    {
        var nom = Champ(fiche.Nom, 120, "nom complet");
        var role = Champ(fiche.Role, 100, "rôle");
        var telephone = Champ(fiche.Telephone, 40, "numéro de téléphone");
        if (fiche.TauxCentimes is < 0 or > 1000000)
            throw new RequeteInvalide("Le taux horaire doit être compris entre 0 et 10 000 DH.");
        using var db = Ouvrir();
        using var commande = Commande(db, null, id.HasValue
            ? "UPDATE employes SET nom=$nom, role=$role, telephone=$tel, taux=$taux WHERE id=$id"
            : "INSERT INTO employes(nom,role,telephone,taux) VALUES ($nom,$role,$tel,$taux)",
            ("$id", id), ("$nom", nom), ("$role", role), ("$tel", telephone), ("$taux", fiche.TauxCentimes));
        if (commande.ExecuteNonQuery() == 0)
            throw new RequeteInvalide("Employé introuvable.", 404);
    }

    public Tableau Tableau(bool admin)
    {
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction(deferred: true);
        var employes = Employes(db, transaction, admin).Where(e => admin || !e.Archive).ToArray();
        var maintenant = Temps.Maintenant();
        var date = Temps.Local(maintenant);
        var aujourdHui = Temps.A(DateOnly.FromDateTime(date.DateTime), TimeOnly.MinValue);
        var pointages = LirePointages(db, transaction, """
            WHERE sortie IS NULL OR sortie >= $jour ORDER BY entree DESC, id DESC
            """, ("$jour", aujourdHui)).GroupBy(p => p.EmployeId).ToDictionary(g => g.Key, g => g.First());
        var lignes = employes.Select(e =>
        {
            if (!pointages.TryGetValue(e.Id, out var pointage))
                return new LignePointage(e.Id, null, null, null, 0, false);
            var fin = pointage.Sortie?.ToUnixTimeSeconds() ?? maintenant;
            var segments = Decouper(pointage, pointage.Entree.ToUnixTimeSeconds(), fin);
            var (debutPause, finPause) = Temps.Pause(DateOnly.FromDateTime(date.DateTime),
                pointage.DebutPause, pointage.MinutesPause);
            return new LignePointage(e.Id, pointage.Id, pointage.Entree, pointage.Sortie,
                segments.Sum(s => s.SecondesPayees), pointage.Sortie is null &&
                maintenant >= debutPause && maintenant < finPause);
        }).ToArray();
        transaction.Commit();
        return new Tableau(date, employes, lignes);
    }

    public void Pointer(int id, bool entree)
    {
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction();
        var heure = Temps.Maintenant();
        var ouvert = TrouverOuvert(db, transaction, id);
        if (entree)
        {
            if (ouvert.HasValue)
                throw new RequeteInvalide("Une entrée est déjà enregistrée pour cet employé.", 409);
            VerifierChevauchement(db, transaction, id, 0, heure, null);
            var pause = Reglages(db, transaction);
            using var commande = Commande(db, transaction, """
                INSERT INTO pointages(employe, entree, taux, debut_pause, minutes_pause)
                SELECT id, $heure, taux, $debut, $minutes FROM employes WHERE id=$id AND archive=0
                """, ("$heure", heure), ("$debut", pause.Debut), ("$minutes", pause.Minutes), ("$id", id));
            if (commande.ExecuteNonQuery() == 0) throw new RequeteInvalide("Employé introuvable ou retiré de l’équipe.", 404);
        }
        else
        {
            if (!ouvert.HasValue)
                throw new RequeteInvalide("Aucune entrée en cours pour cet employé.", 409);
            if (heure <= ouvert.Value.Entree)
                throw new RequeteInvalide("La sortie doit être postérieure à l’entrée.", 409);
            using var commande = Commande(db, transaction,
                "UPDATE pointages SET sortie=$heure, version=version+1 WHERE id=$id",
                ("$heure", heure), ("$id", ouvert.Value.Id));
            commande.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public PointageDetail Detail(int id)
    {
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction(deferred: true);
        var (pointage, version) = LirePointage(db, transaction, id);
        using var commande = Commande(db, transaction, """
            SELECT date, avant_entree, avant_sortie, apres_entree, apres_sortie, motif
            FROM corrections WHERE pointage=$id ORDER BY id DESC
            """, ("$id", id));
        using var lecture = commande.ExecuteReader();
        var historique = new List<Historique>();
        while (lecture.Read())
            historique.Add(new Historique(Temps.Local(lecture.GetInt64(0)), Temps.Local(lecture.GetInt64(1)),
                DateNullable(lecture, 2), Temps.Local(lecture.GetInt64(3)), DateNullable(lecture, 4), lecture.GetString(5)));
        return new PointageDetail(pointage, version.ToString(CultureInfo.InvariantCulture), historique.ToArray());
    }

    public void Corriger(int id, Correction correction)
    {
        var debut = Temps.Lire(correction.Entree);
        long? fin = string.IsNullOrWhiteSpace(correction.Sortie) ? null : Temps.Lire(correction.Sortie);
        var motif = Champ(correction.Motif, 300, "motif");
        var maintenant = Temps.Maintenant();
        if (debut > maintenant || fin > maintenant || fin <= debut)
            throw new RequeteInvalide("La sortie doit suivre l’entrée. Les heures futures sont refusées.");
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction();
        var (ancien, version) = LirePointage(db, transaction, id);
        if (correction.Version != version.ToString(CultureInfo.InvariantCulture))
            throw new RequeteInvalide("Ce pointage a été actualisé. Rouvre la fenêtre avant de le corriger.", 409);
        if (ancien.Entree.ToUnixTimeSeconds() == debut && ancien.Sortie?.ToUnixTimeSeconds() == fin)
            throw new RequeteInvalide("Modifie au moins une heure avant d’enregistrer.");
        VerifierChevauchement(db, transaction, ancien.EmployeId, id, debut, fin);
        using var audit = Commande(db, transaction, """
            INSERT INTO corrections(pointage,date,avant_entree,avant_sortie,apres_entree,apres_sortie,motif)
            VALUES ($id,$date,$ae,$as,$ne,$ns,$motif)
            """, ("$id", id), ("$date", maintenant), ("$ae", ancien.Entree.ToUnixTimeSeconds()),
            ("$as", ancien.Sortie?.ToUnixTimeSeconds()), ("$ne", debut), ("$ns", fin), ("$motif", motif));
        audit.ExecuteNonQuery();
        using var commande = Commande(db, transaction,
            "UPDATE pointages SET entree=$entree, sortie=$sortie, version=version+1 WHERE id=$id",
            ("$id", id), ("$entree", debut), ("$sortie", fin));
        commande.ExecuteNonQuery();
        transaction.Commit();
    }

    public Retrait RetirerEmploye(int id)
    {
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction();
        using var existe = Commande(db, transaction, "SELECT archive FROM employes WHERE id=$id", ("$id", id));
        if (existe.ExecuteScalar() is not long archive) throw new RequeteInvalide("Employé introuvable.", 404);
        if (archive != 0) throw new RequeteInvalide("Cet employé est déjà retiré de l’équipe.", 409);
        if (TrouverOuvert(db, transaction, id).HasValue)
            throw new RequeteInvalide("Cet employé est encore pointé. Enregistre sa sortie avant de le retirer.", 409);
        using var compte = Commande(db, transaction, "SELECT COUNT(*) FROM pointages WHERE employe=$id", ("$id", id));
        var supprime = (long)compte.ExecuteScalar()! == 0;
        // Un employé qui a déjà pointé est archivé : ses heures restent dans la paie.
        using var commande = Commande(db, transaction, supprime
            ? "DELETE FROM employes WHERE id=$id"
            : "UPDATE employes SET archive=1 WHERE id=$id", ("$id", id));
        commande.ExecuteNonQuery();
        transaction.Commit();
        return new Retrait(supprime);
    }

    public void ReintegrerEmploye(int id)
    {
        using var db = Ouvrir();
        using var commande = Commande(db, null, "UPDATE employes SET archive=0 WHERE id=$id AND archive=1", ("$id", id));
        if (commande.ExecuteNonQuery() == 0) throw new RequeteInvalide("Aucun ancien employé ne correspond.", 404);
    }

    public LigneJournal[] Journal()
    {
        using var db = Ouvrir();
        using var commande = Commande(db, null, """
            SELECT c.pointage, p.employe, e.nom, c.date, c.avant_entree, c.avant_sortie,
                c.apres_entree, c.apres_sortie, c.motif
            FROM corrections c JOIN pointages p ON p.id = c.pointage JOIN employes e ON e.id = p.employe
            ORDER BY c.id DESC LIMIT 1000
            """);
        using var lecture = commande.ExecuteReader();
        var lignes = new List<LigneJournal>();
        while (lecture.Read())
            lignes.Add(new LigneJournal(lecture.GetInt32(0), lecture.GetInt32(1), lecture.GetString(2),
                Temps.Local(lecture.GetInt64(3)), Temps.Local(lecture.GetInt64(4)), DateNullable(lecture, 5),
                Temps.Local(lecture.GetInt64(6)), DateNullable(lecture, 7), lecture.GetString(8)));
        return lignes.ToArray();
    }

    public Rapport RapportMensuel(string? mois)
    {
        if (!DateOnly.TryParseExact(mois + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var premierJour) || premierJour.Year is < 2000 or > 2099)
            throw new RequeteInvalide("Choisis un mois valide.");
        var debut = Temps.A(premierJour, TimeOnly.MinValue);
        var fin = Temps.A(premierJour.AddMonths(1), TimeOnly.MinValue);
        using var db = Ouvrir();
        using var transaction = db.BeginTransaction(deferred: true);
        var employes = Employes(db, transaction, true);
        var pointages = LirePointages(db, transaction, """
            WHERE entree < $fin AND (sortie IS NULL OR sortie > $debut) ORDER BY entree DESC, id DESC
            """, ("$debut", debut), ("$fin", fin));
        transaction.Commit();
        var maintenant = Temps.Maintenant();
        var lignes = new List<LigneMensuelle>();
        foreach (var p in pointages)
        {
            var arrivee = Math.Max(p.Entree.ToUnixTimeSeconds(), debut);
            if (p.Sortie is { } sortie)
                lignes.AddRange(Decouper(p, arrivee, Math.Min(fin, sortie.ToUnixTimeSeconds())));
            else if (arrivee <= maintenant)
                lignes.Add(new LigneMensuelle(p.Id, p.EmployeId, DateOnly.FromDateTime(Temps.Local(arrivee).DateTime),
                    p.Entree, null, 0, 0, p.TauxCentimes, p.Corrige));
        }
        var groupes = lignes.ToLookup(l => l.EmployeId);
        var totaux = employes.Select(e =>
        {
            var lignesEmploye = groupes[e.Id];
            var montant = lignesEmploye.Sum(l => (long)l.SecondesPayees * l.TauxCentimes);
            // Montants positifs : arrondi au centime une seule fois par employé et par mois.
            return new TotalMensuel(e.Id, lignesEmploye.Sum(l => l.SecondesPayees), (montant + 1800) / 3600,
                lignesEmploye.Count(l => l.Sortie is null));
        }).ToArray();
        return new Rapport(employes, lignes.OrderByDescending(l => l.Date).ThenByDescending(l => l.Entree).ToArray(), totaux);
    }

    private static IEnumerable<LigneMensuelle> Decouper(Pointage p, long debut, long fin)
    {
        while (debut < fin)
        {
            var jour = DateOnly.FromDateTime(Temps.Local(debut).DateTime);
            var finJour = Math.Min(fin, Temps.A(jour.AddDays(1), TimeOnly.MinValue));
            var (debutPause, finPause) = Temps.Pause(jour, p.DebutPause, p.MinutesPause);
            var pause = Temps.Intersection(debut, finJour, debutPause, finPause);
            yield return new LigneMensuelle(p.Id, p.EmployeId, jour, Temps.Local(debut), Temps.Local(finJour),
                pause, (int)(finJour - debut) - pause, p.TauxCentimes, p.Corrige);
            debut = finJour;
        }
    }

    private static bool Configure(SqliteConnection db, SqliteTransaction? transaction)
    {
        using var commande = Commande(db, transaction, "SELECT EXISTS(SELECT 1 FROM comptes)");
        return (long)commande.ExecuteScalar()! != 0;
    }

    private static Pause Reglages(SqliteConnection db, SqliteTransaction? transaction)
    {
        using var commande = Commande(db, transaction, "SELECT debut, minutes FROM reglages WHERE id=1");
        using var lecture = commande.ExecuteReader();
        lecture.Read();
        return new Pause(lecture.GetString(0), lecture.GetInt32(1));
    }

    private static Employe[] Employes(SqliteConnection db, SqliteTransaction transaction, bool admin)
    {
        using var commande = Commande(db, transaction, admin
            ? "SELECT id,nom,role,telephone,taux,archive,(SELECT COUNT(*) FROM pointages WHERE employe=employes.id) FROM employes ORDER BY nom COLLATE NOCASE,id"
            : "SELECT id,nom,role,archive FROM employes ORDER BY nom COLLATE NOCASE,id");
        using var lecture = commande.ExecuteReader();
        var resultats = new List<Employe>();
        while (lecture.Read())
            resultats.Add(new Employe(lecture.GetInt32(0), lecture.GetString(1), lecture.GetString(2),
                admin ? lecture.GetString(3) : null, admin ? lecture.GetInt32(4) : null,
                lecture.GetBoolean(admin ? 5 : 3), admin ? lecture.GetInt32(6) : 0));
        return resultats.ToArray();
    }

    private const string SelectionPointages = """
        SELECT id, employe, entree, sortie, taux, debut_pause, minutes_pause,
            EXISTS(SELECT 1 FROM corrections WHERE pointage=pointages.id), version
        FROM pointages
        """;

    private static Pointage[] LirePointages(SqliteConnection db, SqliteTransaction transaction, string suffixe,
        params (string, object?)[] parametres)
    {
        using var commande = Commande(db, transaction, SelectionPointages + " " + suffixe, parametres);
        using var lecture = commande.ExecuteReader();
        var pointages = new List<Pointage>();
        while (lecture.Read()) pointages.Add(VersPointage(lecture));
        return pointages.ToArray();
    }

    private static (Pointage, int) LirePointage(SqliteConnection db, SqliteTransaction transaction, int id)
    {
        using var commande = Commande(db, transaction, SelectionPointages + " WHERE id=$id", ("$id", id));
        using var lecture = commande.ExecuteReader();
        if (!lecture.Read()) throw new RequeteInvalide("Pointage introuvable.", 404);
        return (VersPointage(lecture), lecture.GetInt32(8));
    }

    private static Pointage VersPointage(SqliteDataReader lecture) => new(lecture.GetInt32(0),
        lecture.GetInt32(1), Temps.Local(lecture.GetInt64(2)), DateNullable(lecture, 3),
        lecture.GetInt32(4), lecture.GetString(5), lecture.GetInt32(6), lecture.GetBoolean(7));

    private static (int Id, long Entree)? TrouverOuvert(SqliteConnection db, SqliteTransaction transaction, int employe)
    {
        using var commande = Commande(db, transaction, """
            SELECT id, entree FROM pointages WHERE employe=$employe AND sortie IS NULL
            """, ("$employe", employe));
        using var lecture = commande.ExecuteReader();
        return lecture.Read() ? (lecture.GetInt32(0), lecture.GetInt64(1)) : null;
    }

    private static void VerifierChevauchement(SqliteConnection db, SqliteTransaction transaction, int employe,
        int id, long debut, long? fin)
    {
        using var commande = Commande(db, transaction, """
            SELECT EXISTS(SELECT 1 FROM pointages WHERE employe=$employe AND id<>$id
                AND ($fin IS NULL OR entree < $fin) AND (sortie IS NULL OR sortie > $debut))
            """, ("$employe", employe), ("$id", id), ("$debut", debut), ("$fin", fin));
        if ((long)commande.ExecuteScalar()! != 0)
            throw new RequeteInvalide("Ces heures chevauchent un autre pointage de cet employé.", 409);
    }

    private static DateTimeOffset? DateNullable(SqliteDataReader lecture, int colonne) =>
        lecture.IsDBNull(colonne) ? null : Temps.Local(lecture.GetInt64(colonne));

    private static string Champ(string? valeur, int limite, string nom)
    {
        var texte = valeur?.Trim();
        if (string.IsNullOrEmpty(texte) || texte.Length > limite || texte.Any(char.IsControl))
            throw new RequeteInvalide($"Vérifie le champ « {nom} » ({limite} caractères maximum).");
        return texte;
    }

    private static void ValiderMotDePasse(string? motDePasse)
    {
        if (motDePasse is null or { Length: < 12 or > 128 } || string.IsNullOrWhiteSpace(motDePasse))
            throw new RequeteInvalide("Chaque mot de passe doit comporter entre 12 et 128 caractères.");
    }

    private static (byte[] Sel, byte[] Empreinte) DeriverCompte(string motDePasse)
    {
        var sel = RandomNumberGenerator.GetBytes(24);
        return (sel, Deriver(motDePasse, sel));
    }

    private static byte[] Deriver(string motDePasse, byte[] sel) =>
        Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, 600_000, HashAlgorithmName.SHA256, 32);

    private static SqliteCommand Commande(SqliteConnection db, SqliteTransaction? transaction, string sql,
        params (string Nom, object? Valeur)[] parametres)
    {
        var commande = db.CreateCommand();
        commande.Transaction = transaction;
        commande.CommandText = sql;
        foreach (var (nom, valeur) in parametres) commande.Parameters.AddWithValue(nom, valeur ?? DBNull.Value);
        return commande;
    }
}
