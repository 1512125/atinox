using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed class FenetreConnexion : Form
{
    private readonly TextBox adresse;
    private readonly TextBox code;
    private readonly TextBox motDePasse;
    private readonly ComboBox compte = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340, AccessibleName = "Compte" };
    private readonly Button connexion = Interface.Bouton("Se connecter");
    private readonly Button configurer = Interface.Bouton("Créer les comptes", Interface.Marine);
    private readonly Label statut = Interface.TexteSecondaire("");
    private readonly bool hoteLocal;

    public FenetreConnexion()
    {
        Interface.Fenetre(this, "Atinox · Connexion", new Size(500, 505));
        MinimumSize = new Size(475, 515);
        var bloc = Interface.Colonne(38);
        Controls.Add(bloc);
        bloc.Controls.Add(Interface.Titre("ATINOX", 27));
        bloc.Controls.Add(Interface.Titre("Pointage & paie", 16));
        AdresseHote? hote = null;
        try { hote = AdresseHote.Lire(); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            statut.Text = "La connexion enregistrée n’a pas pu être lue.";
        }
        hoteLocal = hote?.Adresse == "127.0.0.1:47931";
        adresse = Interface.Champ(bloc, "Adresse du PC hôte", hote?.Adresse ?? "", limite: 250);
        code = Interface.Champ(bloc, "Code de connexion", hote?.Code ?? "", limite: 90);
        bloc.Controls.Add(Interface.TexteSecondaire("Compte"));
        compte.Items.AddRange(["Secrétaire", "Administrateur"]);
        compte.SelectedIndex = hoteLocal ? 0 : 1;
        bloc.Controls.Add(compte);
        motDePasse = Interface.Champ(bloc, "Mot de passe", secret: true, limite: 128);
        var actions = Interface.Ligne();
        actions.Controls.Add(connexion);
        actions.Controls.Add(configurer);
        bloc.Controls.Add(actions);
        statut.MaximumSize = new Size(390, 0);
        bloc.Controls.Add(statut);
        AcceptButton = connexion;
        connexion.Click += async (_, _) => await Ouvrir(false);
        configurer.Click += async (_, _) => await Ouvrir(true);
        configurer.Visible = false;
        if (hoteLocal)
        {
            adresse.ReadOnly = code.ReadOnly = true;
            Shown += async (_, _) => await VerifierConfiguration();
        }
    }

    private async Task VerifierConfiguration()
    {
        try
        {
            using var client = ConstruireClient();
            var etat = await client.Lire<Initialisation>("initialisation");
            configurer.Visible = !etat.Configure;
            if (!etat.Configure) statut.Text = "Crée les deux comptes pour mettre Atinox en service.";
        }
        catch (Exception erreur)
        {
            statut.Text = erreur.Message;
            configurer.Visible = true;
        }
    }

    private async Task Ouvrir(bool configuration)
    {
        connexion.Enabled = configurer.Enabled = false;
        statut.Text = "";
        try
        {
            using var client = ConstruireClient();
            if (configuration)
            {
                var etat = await client.Lire<Initialisation>("initialisation");
                if (!etat.Configure)
                {
                    using var formulaire = new FormulaireComptes();
                    if (formulaire.ShowDialog(this) != DialogResult.OK) return;
                    await client.Envoyer(HttpMethod.Post, "initialisation", formulaire.Saisie);
                    compte.SelectedIndex = 1;
                    statut.Text = "Comptes créés. Connecte-toi en tant qu’administrateur.";
                }
                configurer.Visible = false;
                return;
            }
            await client.Connecter(new Identifiants(compte.SelectedIndex == 0 ? "secretaire" : "admin",
                motDePasse.Text));
            if (!hoteLocal)
            {
                try { Saisie().Garder(); }
                catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
                {
                    Interface.Alerte(this, new InvalidOperationException("L’adresse du PC hôte n’a pas pu être mémorisée."));
                }
            }
            motDePasse.Clear();
            using var bureau = new FenetreBureau(client, hoteLocal);
            Hide();
            try { bureau.ShowDialog(); }
            finally { Show(); }
            try { await client.Envoyer(HttpMethod.Delete, "session"); }
            catch (Exception erreur) when (erreur is ApiException or InvalidOperationException) { }
            motDePasse.Focus();
        }
        catch (Exception erreur)
        {
            statut.Text = erreur.Message;
            if (hoteLocal && erreur is ApiException { Statut: System.Net.HttpStatusCode.Unauthorized })
                await VerifierConfiguration();
        }
        finally
        {
            connexion.Enabled = true;
            configurer.Enabled = true;
        }
    }

    private AdresseHote Saisie() => new(adresse.Text.Trim(), code.Text.Trim());
    private Client ConstruireClient() => new(Saisie());
}
