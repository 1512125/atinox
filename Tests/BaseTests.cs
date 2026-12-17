using Atinox.Commun;
using Atinox.Serveur;
using Xunit;

namespace Atinox.Tests;

public sealed class BaseTests : IDisposable
{
    private readonly string dossier = Path.Combine(Path.GetTempPath(), "atinox-tests-" + Guid.NewGuid().ToString("N"));
    private readonly Base db;

    public BaseTests()
    {
        Directory.CreateDirectory(dossier);
        db = new Base(Path.Combine(dossier, "test.sqlite3"));
        db.Initialiser();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(dossier, true);
    }

    private int Ajouter(string nom)
    {
        db.EnregistrerEmploye(null, new FicheEmploye(nom, "Agent (fictif)", "0600000000", 2500));
        return db.Tableau(true).Employes.Single(e => e.Nom == nom).Id;
    }

    [Fact]
    public void Double_entree_refusee()
    {
        var id = Ajouter("Employé Test A");
        db.Pointer(id, true);
        var erreur = Assert.Throws<RequeteInvalide>(() => db.Pointer(id, true));
        Assert.Equal(409, erreur.Statut);
    }

    [Fact]
    public void Employe_sans_pointage_supprime_definitivement()
    {
        var id = Ajouter("Employé Test B");
        Assert.True(db.RetirerEmploye(id).Supprime);
        Assert.DoesNotContain(db.Tableau(true).Employes, e => e.Id == id);
    }

    [Fact]
    public void Employe_pointe_ne_peut_pas_etre_retire()
    {
        var id = Ajouter("Employé Test C");
        db.Pointer(id, true);
        var erreur = Assert.Throws<RequeteInvalide>(() => db.RetirerEmploye(id));
        Assert.Equal(409, erreur.Statut);
    }

    [Fact]
    public void Employe_avec_historique_archive_puis_reintegre()
    {
        var id = Ajouter("Employé Test D");
        db.Pointer(id, true);
        Thread.Sleep(1100);
        db.Pointer(id, false);
        Assert.False(db.RetirerEmploye(id).Supprime);
        Assert.True(db.Tableau(true).Employes.Single(e => e.Id == id).Archive);
        Assert.DoesNotContain(db.Tableau(false).Employes, e => e.Id == id);
        Assert.Equal(404, Assert.Throws<RequeteInvalide>(() => db.Pointer(id, true)).Statut);
        var mois = DateTime.Now.ToString("yyyy-MM");
        Assert.Contains(db.RapportMensuel(mois).Lignes, l => l.EmployeId == id);
        db.ReintegrerEmploye(id);
        Assert.False(db.Tableau(true).Employes.Single(e => e.Id == id).Archive);
    }

    [Fact]
    public void Correction_apparait_dans_le_journal()
    {
        var id = Ajouter("Employé Test E");
        db.Pointer(id, true);
        var pointage = db.Tableau(true).Pointages.Single(p => p.EmployeId == id).PointageId!.Value;
        var detail = db.Detail(pointage);
        var entree = detail.Pointage.Entree.AddMinutes(-30).ToString("yyyy-MM-ddTHH:mm:ss");
        db.Corriger(pointage, new Correction(entree, null, "Oubli de pointage (test)", detail.Version));
        var ligne = Assert.Single(db.Journal());
        Assert.Equal("Employé Test E", ligne.Nom);
        Assert.Equal("Oubli de pointage (test)", ligne.Motif);
    }
}
