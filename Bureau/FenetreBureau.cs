using System.Globalization;
using System.Net;
using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed class FenetreBureau : Form
{
    private readonly Client client;
    private readonly bool admin;
    private readonly bool hote;
    private readonly System.Windows.Forms.Timer minuterie;
    private readonly TabControl onglets = new() { Dock = DockStyle.Fill };
    private readonly Label statut = new() { Text = "Connexion au PC hôte…", Dock = DockStyle.Fill,
        AutoEllipsis = true, ForeColor = Interface.Secondaire, Padding = new Padding(14, 6, 8, 0) };
    private readonly TabPage ongletPointage = new("Pointage");
    private readonly TabPage ongletEquipe = new("Employés");
    private readonly TabPage ongletRapport = new("Paie mensuelle");
    private readonly TabPage ongletPause = new("Réglages");
    private readonly DataGridView pointages = Interface.Grille(("Employé", 146), ("Rôle", 108),
        ("Entrée", 109), ("Sortie", 109), ("Temps payé", 127), ("État", 104));
    private readonly DataGridView employes = Interface.Grille(("Nom complet", 146), ("Rôle", 100),
        ("Téléphone", 105), ("Taux horaire", 100));
    private readonly DataGridView resume = Interface.Grille(("Employé", 150), ("Heures payées", 110),
        ("Montant du mois", 110), ("Pointages ouverts", 90));
    private readonly DataGridView details = Interface.Grille(("Jour", 80), ("Entrée", 104), ("Sortie", 104),
        ("Pause déduite", 96), ("Temps payé", 104), ("Taux / h", 85), ("État", 95));
    private readonly Button entree = Interface.Bouton("Marquer l’entrée", Interface.Vert);
    private readonly Button sortie = Interface.Bouton("Marquer la sortie", Interface.Rouge);
    private readonly Button corriger = Interface.Bouton("Voir ou corriger le pointage");
    private readonly Label apercu = Interface.TexteSecondaire("");
    private readonly Label sansEmployes = Interface.TexteSecondaire("");
    private readonly Label titreDetail = Interface.Titre("Détail journalier", 14);
    private readonly DateTimePicker mois = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "MMMM yyyy",
        ShowUpDown = true, Width = 155, AccessibleName = "Mois de paie", Margin = new Padding(0, 6, 10, 0) };
    private readonly TextBox heurePause;
    private readonly NumericUpDown minutesPause = new() { Minimum = 1, Maximum = 240, Value = 60, Width = 110,
        AccessibleName = "Durée de la pause en minutes" };
    private readonly TextBox adresses;
    private readonly TextBox code;
    private Tableau? tableau;
    private Rapport? rapport;
    private string? moisCharge;
    private bool reglageCharge;
    private bool occupe;
    private bool fermerApres;

    public FenetreBureau(Client client, bool hote)
    {
        this.client = client;
        this.hote = hote;
        admin = client.Compte == "admin";
        minuterie = new System.Windows.Forms.Timer { Interval = admin ? 30_000 : 5_000 };
        Interface.Fenetre(this, "Atinox · Pointage et paie", new Size(1060, 690));
        MinimumSize = new Size(880, 620);
        var racine = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3,
            Margin = Padding.Empty };
        racine.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        racine.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        racine.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        Controls.Add(racine);
        racine.Controls.Add(Entete(), 0, 0);
        racine.Controls.Add(onglets, 0, 1);
        racine.Controls.Add(statut, 0, 2);
        onglets.TabPages.Add(ongletPointage);
        if (admin) onglets.TabPages.AddRange([ongletEquipe, ongletRapport, ongletPause]);

        var barrePointage = Interface.Ligne();
        barrePointage.Controls.Add(admin ? corriger : entree);
        if (!admin) barrePointage.Controls.Add(sortie);
        barrePointage.Controls.Add(Actualiser());
        ongletPointage.Controls.Add(Section("Pointage de l’équipe", barrePointage, apercu, pointages, sansEmployes));
        pointages.SelectionChanged += (_, _) => BoutonsPointage();
        entree.Click += async (_, _) => await Pointer(true);
        sortie.Click += async (_, _) => await Pointer(false);
        corriger.Click += async (_, _) => await Corriger(pointages.CurrentRow?.Tag is int e
            ? tableau?.Pointages.FirstOrDefault(p => p.EmployeId == e)?.PointageId : null);
        BoutonsPointage();

        var barreEquipe = Interface.Ligne();
        var ajouter = Interface.Bouton("Ajouter un employé");
        var modifier = Interface.Bouton("Modifier la fiche", Interface.Marine);
        barreEquipe.Controls.AddRange([ajouter, modifier, Actualiser()]);
        ongletEquipe.Controls.Add(Section("Fiches employés", barreEquipe, employes));
        ajouter.Click += async (_, _) => await Fiche(null);
        modifier.Click += async (_, _) => await Fiche(employes.CurrentRow?.Tag is int id
            ? tableau?.Employes.FirstOrDefault(e => e.Id == id) : null, selectionNecessaire: true);
        employes.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && employes.Rows[e.RowIndex].Tag is int id)
                await Fiche(tableau?.Employes.FirstOrDefault(p => p.Id == id), selectionNecessaire: true);
        };

        var barrePaie = Interface.Ligne();
        barrePaie.Controls.Add(mois);
        barrePaie.Controls.Add(Actualiser());
        var editerPointage = Interface.Bouton("Voir ou corriger le pointage", Interface.Marine);
        barrePaie.Controls.Add(editerPointage);
        ongletRapport.Controls.Add(VueRapport(barrePaie));
        mois.ValueChanged += async (_, _) => await Executer(() => Rafraichir());
        resume.SelectionChanged += (_, _) => AfficherDetails();
        editerPointage.Click += async (_, _) => await Corriger(moisCharge == MoisChoisi() ? details.CurrentRow?.Tag as int? : null);
        details.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && moisCharge == MoisChoisi()) await Corriger(details.Rows[e.RowIndex].Tag as int?);
        };

        var reglages = Interface.Colonne(26);
        ongletPause.Controls.Add(reglages);
        reglages.Controls.Add(Interface.Titre("Pause quotidienne"));
        heurePause = Interface.Champ(reglages, "Heure de début (HH:mm)", largeur: 110, limite: 5);
        reglages.Controls.Add(Interface.TexteSecondaire("Durée en minutes"));
        reglages.Controls.Add(minutesPause);
        reglages.Controls.Add(Interface.TexteSecondaire("Le nouveau réglage s’applique aux prochaines entrées."));
        var sauver = Interface.Bouton("Enregistrer la pause");
        reglages.Controls.Add(sauver);
        sauver.Click += async (_, _) => await Executer(async () =>
        {
            if (!reglageCharge) throw new InvalidOperationException("Charge les réglages avant de les modifier.");
            await client.Envoyer(HttpMethod.Put, "pause", new Pause(heurePause.Text.Trim(), (int)minutesPause.Value));
            statut.Text = "Pause enregistrée.";
        });
        adresses = Interface.Champ(reglages, "Adresse du PC hôte sur le Wi-Fi", largeur: 480);
        adresses.ReadOnly = true;
        code = Interface.Champ(reglages, "Code de connexion à saisir sur le PC administrateur", largeur: 580);
        code.ReadOnly = true;
        var connecter = Interface.Bouton("Actualiser les adresses", Interface.Marine);
        reglages.Controls.Add(connecter);
        connecter.Click += async (_, _) => await Executer(ChargerAdresse);

        onglets.SelectedIndexChanged += async (_, _) => await Executer(() => Rafraichir());
        minuterie.Tick += async (_, _) =>
        {
            if (onglets.SelectedTab != ongletPause) await Executer(() => Rafraichir(), automatique: true);
        };
        Shown += async (_, _) =>
        {
            minuterie.Start();
            await Executer(() => Rafraichir(), automatique: true);
        };
        FormClosing += (_, e) =>
        {
            if (occupe) e.Cancel = true;
            else minuterie.Stop();
        };
        FormClosed += (_, _) => minuterie.Dispose();
    }

    private Control Entete()
    {
        var bloc = new TableLayoutPanel { BackColor = Interface.Marine, Dock = DockStyle.Fill, ColumnCount = 3,
            Padding = new Padding(18, 13, 12, 10), Margin = Padding.Empty };
        bloc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bloc.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var titre = Interface.Titre("ATINOX  /  Pointage & paie", 19);
        titre.ForeColor = Color.White;
        titre.Anchor = AnchorStyles.Left;
        titre.Margin = Padding.Empty;
        bloc.Controls.Add(titre, 0, 0);
        var role = Interface.TexteSecondaire(admin ? "Administrateur" : "Secrétaire");
        role.ForeColor = Color.White;
        role.Anchor = AnchorStyles.Right;
        role.Margin = new Padding(4, 0, 20, 0);
        bloc.Controls.Add(role, 1, 0);
        var quitter = Interface.Bouton("Se déconnecter", Interface.Bleu);
        quitter.Click += (_, _) =>
        {
            if (occupe) fermerApres = true;
            else Close();
        };
        bloc.Controls.Add(quitter, 2, 0);
        return bloc;
    }

    private Button Actualiser()
    {
        var bouton = Interface.Bouton("Actualiser", Interface.Marine);
        bouton.Click += async (_, _) => await Executer(() => Rafraichir());
        return bouton;
    }

    private static TableLayoutPanel Panneau(string titre, Control barre, int lignes)
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Interface.Fond,
            Padding = new Padding(19, 16, 19, 10), ColumnCount = 1, RowCount = lignes };
        page.Controls.Add(Interface.Titre(titre), 0, 0);
        page.Controls.Add(barre, 0, 1);
        return page;
    }

    private static Control Section(string titre, Control barre, params Control[] controles)
    {
        var page = Panneau(titre, barre, controles.Length + 2);
        foreach (var controle in new Control[] { page.GetControlFromPosition(0, 0)!, barre }.Concat(controles))
            page.RowStyles.Add(new RowStyle(controle is DataGridView ? SizeType.Percent : SizeType.AutoSize, 100));
        for (var index = 0; index < controles.Length; index++) page.Controls.Add(controles[index], 0, index + 2);
        return page;
    }

    private Control VueRapport(Control barre)
    {
        var page = Panneau("Paie mensuelle", barre, 5);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 39));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 61));
        titreDetail.Margin = new Padding(0, 15, 0, 7);
        page.Controls.Add(resume, 0, 2);
        page.Controls.Add(titreDetail, 0, 3);
        page.Controls.Add(details, 0, 4);
        return page;
    }

    private async Task Executer(Func<Task> action, bool automatique = false)
    {
        if (occupe) return;
        occupe = true;
        BoutonsPointage();
        try { await action(); }
        catch (ApiException erreur) when (erreur.Statut == HttpStatusCode.Unauthorized)
        {
            Interface.Alerte(this, erreur);
            fermerApres = true;
        }
        catch (Exception erreur)
        {
            statut.Text = erreur.Message;
            if (!automatique) Interface.Alerte(this, erreur);
        }
        finally
        {
            occupe = false;
            BoutonsPointage();
            if (fermerApres) Close();
        }
    }

    private async Task Rafraichir()
    {
        if (onglets.SelectedTab == ongletPause)
        {
            if (!reglageCharge)
            {
                var pause = await client.Lire<Pause>("pause");
                heurePause.Text = pause.Debut;
                minutesPause.Value = pause.Minutes;
                reglageCharge = true;
                await ChargerAdresse();
            }
            return;
        }

        if (onglets.SelectedTab == ongletRapport)
        {
            var demande = MoisChoisi();
            rapport = await client.Lire<Rapport>($"rapport?mois={demande}");
            moisCharge = demande;
            if (MoisChoisi() != demande) return;
            var parId = rapport.Employes.ToDictionary(e => e.Id);
            Interface.Remplir(resume, rapport.Totaux.Select(t => (t.EmployeId, new object?[]
            {
                parId[t.EmployeId].Nom, Interface.Duree(t.SecondesPayees), Interface.Dirhams(t.MontantCentimes), t.Incomplets
            })));
            AfficherDetails();
        }
        else
        {
            tableau = await client.Lire<Tableau>("tableau");
            var parId = tableau.Pointages.ToDictionary(p => p.EmployeId);
            Interface.Remplir(pointages, tableau.Employes.Select(e =>
            {
                var p = parId[e.Id];
                var etat = Etat(p, tableau.Heure);
                return (e.Id, new object?[]
                {
                    e.Nom, e.Role, Interface.Horodatage(p.Entree), Interface.Horodatage(p.Sortie),
                    p.Entree.HasValue ? Interface.Duree(p.SecondesPayees) : "—", etat
                });
            }));
            if (admin) Interface.Remplir(employes, tableau.Employes.Select(e => (e.Id, new object?[]
                { e.Nom, e.Role, e.Telephone, Interface.Dirhams(e.TauxCentimes ?? 0) })));
            apercu.Text = $"{tableau.Heure:dddd d MMMM yyyy}   •   {tableau.Pointages.Count(p => p.Entree.HasValue && !p.Sortie.HasValue)} pointage(s) ouvert(s)";
            sansEmployes.Text = tableau.Employes.Length == 0
                ? admin ? "Ajoute un employé dans l’onglet Employés pour commencer."
                    : "Aucun employé enregistré. Demande à l’administrateur d’ajouter l’équipe."
                : "";
        }
        statut.Text = $"Connecté au PC hôte  ·  Actualisé à {DateTime.Now:HH:mm:ss}";
    }

    private static string Etat(LignePointage p, DateTimeOffset heure)
    {
        if (!p.Entree.HasValue) return "En attente";
        if (p.Sortie.HasValue) return "Sorti";
        if (p.Entree.Value.Date < heure.Date) return "Sortie à vérifier";
        return p.EnPause ? "En pause" : "En service";
    }

    private void AfficherDetails()
    {
        if (rapport is null || moisCharge != MoisChoisi() || resume.CurrentRow?.Tag is not int id)
        {
            titreDetail.Text = "Détail journalier";
            details.Rows.Clear();
            return;
        }
        titreDetail.Text = "Détail journalier  /  " + rapport.Employes.First(e => e.Id == id).Nom;
        Interface.Remplir(details, rapport.Lignes.Where(l => l.EmployeId == id).Select(l => (l.PointageId, new object?[]
        {
            l.Date.ToString("dd/MM/yyyy"), Interface.Horodatage(l.Entree), Interface.Horodatage(l.Sortie),
            l.Sortie.HasValue ? Interface.Duree(l.SecondesPause) : "—",
            l.Sortie.HasValue ? Interface.Duree(l.SecondesPayees) : "—", Interface.Dirhams(l.TauxCentimes),
            l.Sortie.HasValue ? l.Corrige ? "Corrigé" : "Complet" : "À compléter"
        })));
    }

    private string MoisChoisi() => mois.Value.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private async Task ChargerAdresse()
    {
        var connexion = await client.Lire<ConnexionBureau>("connexion");
        adresses.Text = string.Join("  /  ", connexion.Adresses);
        code.Text = connexion.Code;
        statut.Text = connexion.Adresses.Length == 0 ? "Le PC hôte n’a pas d’adresse réseau active." : "Connexion au PC hôte vérifiée.";
    }

    private void BoutonsPointage()
    {
        var selection = pointages.CurrentRow?.Tag as int?;
        var ligne = tableau?.Pointages.FirstOrDefault(p => p.EmployeId == selection);
        var ouvert = ligne?.Entree is not null && ligne.Sortie is null;
        entree.Visible = !ouvert;
        sortie.Visible = ouvert;
        entree.Enabled = hote && !occupe && ligne is not null && !ouvert;
        sortie.Enabled = hote && !occupe && ouvert;
        corriger.Enabled = !occupe && ligne?.PointageId is not null;
    }

    private Task Pointer(bool entrer) => Executer(async () =>
    {
        if (pointages.CurrentRow?.Tag is not int id) return;
        var personne = tableau?.Employes.FirstOrDefault(e => e.Id == id);
        if (personne is null) return;
        var action = entrer ? "entree" : "sortie";
        var libelle = entrer ? "l’entrée" : "la sortie";
        if (MessageBox.Show(this, $"Enregistrer {libelle} de {personne.Nom} à l’heure du PC hôte ?",
                "Confirmer le pointage", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        await client.Envoyer(HttpMethod.Post, $"pointage/{id}/{action}");
        await Rafraichir();
        statut.Text = $"Pointage enregistré pour {personne.Nom}.";
    });

    private Task Fiche(Employe? employe, bool selectionNecessaire = false) => Executer(async () =>
    {
        if (selectionNecessaire && employe is null)
            throw new InvalidOperationException("Sélectionne un employé dans le tableau.");
        using var formulaire = FormulaireSaisie.Employe(employe, fiche => employe is null
            ? client.Envoyer(HttpMethod.Post, "employes", fiche)
            : client.Envoyer(HttpMethod.Put, $"employes/{employe.Id}", fiche));
        if (formulaire.ShowDialog(this) == DialogResult.OK) await Rafraichir();
    });

    private Task Corriger(int? id) => Executer(async () =>
    {
        if (!id.HasValue) throw new InvalidOperationException("Sélectionne un pointage dans le tableau.");
        var detail = await client.Lire<PointageDetail>($"pointage/{id.Value}");
        using var formulaire = FormulaireSaisie.Corriger(detail,
            correction => client.Envoyer(HttpMethod.Put, $"pointage/{id.Value}", correction));
        if (formulaire.ShowDialog(this) == DialogResult.OK) await Rafraichir();
    });
}
