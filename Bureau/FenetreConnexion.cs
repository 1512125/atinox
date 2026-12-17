using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed class FenetreConnexion : Form
{
    private readonly TextBox adresse;
    private readonly TextBox code;
    private readonly TextBox motDePasse;
    private readonly Puce secretaire = new("Secrétaire");
    private readonly Puce administrateur = new("Administrateur");
    private readonly Button connexion = Interface.Bouton("Se connecter", Interface.Style.Principal);
    private readonly Button configurer = Interface.Bouton("Créer les comptes");
    private readonly Label statut = Interface.TexteSecondaire("", 330);
    private readonly bool hoteLocal;
    private bool compteAdmin;

    public FenetreConnexion()
    {
        Interface.Fenetre(this, "Atinox · Connexion", new Size(560, 600));
        MinimumSize = new Size(Interface.Px(480), Interface.Px(560));
        var fond = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, BackColor = Interface.Fond };
        fond.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fond.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fond.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fond.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        fond.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fond.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        Controls.Add(fond);
        var carte = new Carte { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        fond.Controls.Add(carte, 1, 1);
        var bloc = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Interface.Surface,
            Padding = new Padding(Interface.Px(30), Interface.Px(28), Interface.Px(30), Interface.Px(24)) };
        carte.Controls.Add(bloc);
        bloc.Controls.Add(new Label { Text = "A T I N O X", Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true,
            Margin = Padding.Empty });
        var sous = Interface.TexteSecondaire("Pointage & paie");
        sous.Margin = new Padding(0, 0, 0, Interface.Px(10));
        bloc.Controls.Add(sous);

        AdresseHote? hote = null;
        try { hote = AdresseHote.Lire(); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            statut.Text = "La connexion enregistrée n’a pas pu être lue.";
        }
        hoteLocal = hote?.Adresse == "127.0.0.1:47931";
        var champs = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
        adresse = Interface.Champ(champs, "Adresse du PC hôte", hote?.Adresse ?? "", limite: 250);
        adresse.PlaceholderText = "Ex. : 192.168.1.20:47931";
        code = Interface.Champ(champs, "Code de connexion", hote?.Code ?? "", limite: 90);
        code.PlaceholderText = "Affiché dans les réglages du PC hôte";
        champs.Visible = !hoteLocal;
        bloc.Controls.Add(champs);

        bloc.Controls.Add(Interface.Etiquette("Compte"));
        var comptes = Interface.Ligne();
        secretaire.Size = administrateur.Size = new Size(Interface.Px(166), Interface.Px(34));
        secretaire.Margin = new Padding(0, 0, Interface.Px(8), 0);
        administrateur.Margin = Padding.Empty;
        comptes.Controls.AddRange([secretaire, administrateur]);
        bloc.Controls.Add(comptes);
        secretaire.Click += (_, _) => ChoisirCompte(false);
        administrateur.Click += (_, _) => ChoisirCompte(true);
        ChoisirCompte(!hoteLocal);

        motDePasse = Interface.Champ(bloc, "Mot de passe", secret: true, limite: 128);
        ((Bouton)connexion).Largeur = 340;
        connexion.Margin = new Padding(0, Interface.Px(18), 0, 0);
        bloc.Controls.Add(connexion);
        configurer.Margin = new Padding(0, Interface.Px(8), 0, 0);
        bloc.Controls.Add(configurer);
        statut.Margin = new Padding(0, Interface.Px(12), 0, 0);
        bloc.Controls.Add(statut);
        AcceptButton = connexion;
        connexion.Click += async (_, _) => await Ouvrir(false);
        configurer.Click += async (_, _) => await Ouvrir(true);
        configurer.Visible = false;
        if (hoteLocal)
        {
            statut.Text = "Ce PC est le PC hôte.";
            Shown += async (_, _) => await VerifierConfiguration();
        }
        Shown += (_, _) => motDePasse.Focus();
    }

    private void ChoisirCompte(bool admin)
    {
        compteAdmin = admin;
        secretaire.Presse = !admin;
        administrateur.Presse = admin;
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
                    ChoisirCompte(true);
                    statut.Text = "Comptes créés. Connecte-toi en tant qu’administrateur.";
                }
                configurer.Visible = false;
                return;
            }
            await client.Connecter(new Identifiants(compteAdmin ? "admin" : "secretaire",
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
