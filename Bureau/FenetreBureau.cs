using System.Drawing.Drawing2D;
using System.Globalization;
using System.Net;
using System.Text;
using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed class FenetreBureau : Form
{
    private enum Vue { Pointage, Equipe, Paie, Journal, Reglages }
    private enum Etat { Attente, Present, Pause, Sorti, Oubli }

    private readonly Client client;
    private readonly bool admin;
    private readonly bool hote;
    private readonly System.Windows.Forms.Timer minuterie;
    private readonly System.Windows.Forms.Timer horloge = new() { Interval = 1000 };
    private readonly Panel zone = new() { Dock = DockStyle.Fill, BackColor = Interface.Fond };
    private readonly Dictionary<Vue, Control> vues = new();
    private readonly Dictionary<Vue, ElementNav> navigation = new();
    private readonly Notification notification = new();
    private readonly Label connexion = new() { AutoSize = true, ForeColor = Interface.Secondaire, Font = Interface.PolicePetite,
        Text = "Connexion au PC hôte…", Margin = Padding.Empty };
    private readonly Pastille point = new();
    private Vue vue = Vue.Pointage;

    // Pointage
    private readonly Label horlogeTexte = new() { AutoSize = true, Font = Interface.PoliceHorloge, Text = "--:--:--",
        Anchor = AnchorStyles.Right, Margin = Padding.Empty };
    private readonly Label dateTexte = Interface.TexteSecondaire("");
    private readonly Compteur[] compteurs =
    [
        new("Présents", Interface.Vert), new("En pause", Color.FromArgb(217, 165, 33)),
        new("Pas encore arrivés", null), new("Sortis", Interface.Discret)
    ];
    private readonly Avertissement oublis = new();
    private readonly TextBox recherche = Recherche("Rechercher un employé    Ctrl+F");
    private readonly List<Puce> filtres = [];
    private string filtre = "tous";
    private readonly DataGridView pointages = Interface.Grille(("Employé", 210, false), ("État", 130, false),
        ("Entrée", 75, false), ("Sortie", 75, false), ("Temps du jour", 95, true), ("", 135, true));
    private readonly Label vide = Interface.TexteSecondaire("");

    // Employés
    private readonly Label sousTitreEquipe = Interface.TexteSecondaire("");
    private readonly Puce actifs = new("Actifs");
    private readonly Puce anciens = new("Anciens employés");
    private bool voirAnciens;
    private readonly DataGridView employes = Interface.Grille(("Employé", 210, false), ("Téléphone", 110, false),
        ("Taux horaire", 100, true), ("Pointages", 80, true), ("", 120, true));

    // Paie
    private readonly ComboBox mois = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Interface.Px(170),
        AccessibleName = "Mois de paie", Font = Interface.Police, Margin = new Padding(0, Interface.Px(4), Interface.Px(8), 0) };
    private readonly Label titreResume = new() { AutoSize = true, Font = Interface.PoliceSection, Text = "Récapitulatif" };
    private readonly Label titreDetail = new() { AutoSize = true, Font = Interface.PoliceSection, Text = "Détail" };
    private readonly DataGridView resume = Interface.Grille(("Employé", 210, false), ("Heures payées", 100, true),
        ("Taux", 90, true), ("Montant", 110, true), ("État", 110, false));
    private readonly DataGridView details = Interface.Grille(("Jour", 110, false), ("Entrée", 65, false),
        ("Sortie", 95, false), ("Pause déduite", 90, true), ("Temps payé", 85, true), ("Montant", 95, true), ("", 130, true));

    // Journal
    private readonly DataGridView journal = Interface.Grille(("Date", 110, false), ("Employé", 140, false),
        ("Avant", 150, false), ("Après", 150, false), ("Motif", 220, false));

    // Réglages
    private readonly TextBox heurePause = new() { Width = Interface.Px(110), MaxLength = 5, BorderStyle = BorderStyle.FixedSingle,
        AccessibleName = "Heure de début de la pause" };
    private readonly ComboBox minutesPause = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = Interface.Px(130),
        AccessibleName = "Durée de la pause", Font = Interface.Police, FormattingEnabled = true };
    private readonly TextBox adresses = Code();
    private readonly TextBox code = Code();

    private Tableau? tableau;
    private TimeSpan ecartHorloge;
    private Dictionary<int, Employe> parEmploye = new();
    private Dictionary<int, LignePointage> parPointage = new();
    private Rapport? rapport;
    private string? moisCharge;
    private int? employePaie;
    private LigneJournal[] corrections = [];
    private bool reglageCharge;
    private bool occupe;
    private bool remplissage;
    private bool fermerApres;

    public FenetreBureau(Client client, bool hote)
    {
        this.client = client;
        this.hote = hote;
        admin = client.Compte == "admin";
        minuterie = new System.Windows.Forms.Timer { Interval = admin ? 30_000 : 5_000 };
        Interface.Fenetre(this, "Atinox · Pointage et paie", new Size(1180, 740));
        MinimumSize = new Size(Interface.Px(980), Interface.Px(640));
        KeyPreview = true;

        var racine = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty,
            Padding = Padding.Empty, BackColor = Interface.Fond };
        racine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Interface.Px(224)));
        racine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(racine);
        racine.Controls.Add(Laterale(), 0, 0);
        racine.Controls.Add(zone, 1, 0);
        zone.Controls.Add(notification);

        vues[Vue.Pointage] = VuePointage();
        if (admin)
        {
            vues[Vue.Equipe] = VueEquipe();
            vues[Vue.Paie] = VuePaie();
            vues[Vue.Journal] = VueJournal();
            vues[Vue.Reglages] = VueReglages();
        }
        foreach (var controle in vues.Values)
        {
            controle.Visible = false;
            zone.Controls.Add(controle);
        }
        Afficher(Vue.Pointage, charger: false);

        horloge.Tick += (_, _) => AfficherHorloge();
        minuterie.Tick += async (_, _) =>
        {
            if (vue != Vue.Reglages) await Executer(Rafraichir, automatique: true);
        };
        Shown += async (_, _) =>
        {
            minuterie.Start();
            horloge.Start();
            await Executer(Rafraichir, automatique: true);
            if (admin) await Executer(ChargerJournal, automatique: true);
        };
        FormClosing += (_, e) =>
        {
            if (occupe) { e.Cancel = true; fermerApres = true; }
            else { minuterie.Stop(); horloge.Stop(); }
        };
        FormClosed += (_, _) => { minuterie.Dispose(); horloge.Dispose(); };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F) && vue == Vue.Pointage)
        {
            recherche.Focus();
            recherche.SelectAll();
            return true;
        }
        if (keyData == Keys.F5)
        {
            _ = Executer(Rafraichir);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---------- Structure ----------

    private Control Laterale()
    {
        var panneau = new BarreLaterale { Dock = DockStyle.Fill, Padding = new Padding(Interface.Px(12), Interface.Px(18),
            Interface.Px(12), Interface.Px(12)), Margin = Padding.Empty };
        var marque = new Label { Text = "A T I N O X", Font = new Font("Segoe UI", 12.5f, FontStyle.Bold), AutoSize = true,
            Margin = new Padding(Interface.Px(10), 0, 0, 0), ForeColor = Interface.Texte };
        var sous = Interface.TexteSecondaire("Pointage & paie");
        sous.Font = Interface.PolicePetite;
        sous.Margin = new Padding(Interface.Px(10), 0, 0, Interface.Px(16));
        var liste = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = true, Margin = Padding.Empty, Padding = Padding.Empty, BackColor = Interface.Laterale };
        liste.Controls.Add(marque);
        liste.Controls.Add(sous);
        var elements = admin
            ? new[] { (Vue.Pointage, "Aujourd’hui", Interface.IconeHorloge), (Vue.Equipe, "Employés", Interface.IconeEquipe),
                (Vue.Paie, "Paie mensuelle", Interface.IconePaie), (Vue.Journal, "Corrections", Interface.IconeJournal),
                (Vue.Reglages, "Réglages", Interface.IconeReglages) }
            : new[] { (Vue.Pointage, "Pointage", Interface.IconeHorloge) };
        foreach (var (cle, texte, icone) in elements)
        {
            var element = new ElementNav(texte, icone) { Width = Interface.Px(200) };
            element.Click += (_, _) => Afficher(cle);
            navigation[cle] = element;
            liste.Controls.Add(element);
        }

        var pied = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, BackColor = Interface.Laterale,
            Padding = new Padding(Interface.Px(10), Interface.Px(12), Interface.Px(6), 0), Margin = Padding.Empty };
        pied.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pied.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        point.Margin = new Padding(0, Interface.Px(4), Interface.Px(7), 0);
        pied.Controls.Add(point, 0, 0);
        pied.Controls.Add(connexion, 1, 0);
        var role = new Label { Text = admin ? "Administrateur" : "Secrétaire", AutoSize = true, Font = Interface.PolicePetite,
            ForeColor = Interface.Texte, Margin = new Padding(0, Interface.Px(10), 0, 0) };
        pied.Controls.Add(role, 0, 1);
        pied.SetColumnSpan(role, 2);
        var quitter = new LinkLabel { Text = "Se déconnecter", AutoSize = true, Font = Interface.PolicePetite,
            LinkColor = Interface.Accent, ActiveLinkColor = Interface.AccentSurvol, LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = new Padding(0, Interface.Px(4), 0, 0) };
        quitter.LinkClicked += (_, _) =>
        {
            if (occupe) fermerApres = true;
            else Close();
        };
        pied.Controls.Add(quitter, 0, 2);
        pied.SetColumnSpan(quitter, 2);
        panneau.Controls.Add(liste);
        panneau.Controls.Add(pied);
        return panneau;
    }

    private static TableLayoutPanel Page(int lignes)
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = lignes, BackColor = Interface.Fond,
            Padding = new Padding(Interface.Px(28), Interface.Px(22), Interface.Px(28), Interface.Px(24)), Margin = Padding.Empty };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return page;
    }

    private static Control Entete(string titre, Control sousTitre, Control? droite)
    {
        var entete = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, Interface.Px(18)),
            Padding = Padding.Empty, BackColor = Interface.Fond };
        entete.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        entete.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var gauche = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false,
            Margin = Padding.Empty, Padding = Padding.Empty };
        gauche.Controls.Add(Interface.Titre(titre));
        sousTitre.Margin = new Padding(0, Interface.Px(2), 0, 0);
        gauche.Controls.Add(sousTitre);
        entete.Controls.Add(gauche, 0, 0);
        if (droite is not null)
        {
            droite.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            entete.Controls.Add(droite, 1, 0);
        }
        return entete;
    }

    private static Carte CarteAvecGrille(Control? bandeau, DataGridView grille, Label? messageVide = null)
    {
        var carte = new Carte { Dock = DockStyle.Fill };
        carte.Controls.Add(grille);
        if (messageVide is not null)
        {
            messageVide.AutoSize = false;
            messageVide.Dock = DockStyle.Bottom;
            messageVide.Height = Interface.Px(64);
            messageVide.TextAlign = ContentAlignment.MiddleCenter;
            messageVide.ForeColor = Interface.Discret;
            messageVide.BackColor = Interface.Surface;
            messageVide.Visible = false;
            carte.Controls.Add(messageVide);
        }
        if (bandeau is not null) carte.Controls.Add(bandeau);
        return carte;
    }

    private static BandeauCarte Bandeau(params Control[] controles)
    {
        var bandeau = new BandeauCarte { Height = Interface.Px(52) };
        var ligne = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, Padding = Padding.Empty,
            BackColor = Interface.Surface };
        foreach (var c in controles) ligne.Controls.Add(c);
        bandeau.Controls.Add(ligne);
        return bandeau;
    }

    private static TextBox Recherche(string indication) => new()
    {
        PlaceholderText = indication, Width = Interface.Px(320), BorderStyle = BorderStyle.FixedSingle,
        AccessibleName = "Rechercher un employé", Margin = new Padding(0, Interface.Px(4), Interface.Px(14), 0), Font = Interface.Police
    };

    private static TextBox Code() => new()
    {
        ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, Font = Interface.PoliceCode, BackColor = Color.FromArgb(246, 247, 249),
        Width = Interface.Px(420), Margin = new Padding(0, 0, 0, Interface.Px(2))
    };

    private void Afficher(Vue cible, bool charger = true)
    {
        if (!vues.ContainsKey(cible)) return;
        vue = cible;
        foreach (var (cle, controle) in vues) controle.Visible = cle == cible;
        foreach (var (cle, element) in navigation) element.Actif = cle == cible;
        notification.BringToFront();
        if (charger) _ = Executer(Rafraichir);
    }

    // ---------- Vue Pointage ----------

    private Control VuePointage()
    {
        var page = Page(4);
        var droite = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        horlogeTexte.Anchor = AnchorStyles.Right;
        var sousHorloge = Interface.TexteSecondaire("Heure du PC hôte");
        sousHorloge.Font = Interface.PolicePetite;
        sousHorloge.Anchor = AnchorStyles.Right;
        droite.Controls.Add(horlogeTexte);
        droite.Controls.Add(sousHorloge);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Entete(admin ? "Aujourd’hui" : "Pointage", dateTexte, droite), 0, 0);

        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        oublis.Visible = false;
        oublis.Corriger += async (_, _) => await Corriger(oublis.PointageId);
        page.Controls.Add(oublis, 0, 1);

        page.RowStyles.Add(new RowStyle(SizeType.Absolute, Interface.Px(92)));
        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, Interface.Px(16)) };
        for (var i = 0; i < 4; i++)
        {
            stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            compteurs[i].Dock = DockStyle.Fill;
            compteurs[i].Margin = new Padding(i == 0 ? 0 : Interface.Px(6), 0, i == 3 ? 0 : Interface.Px(6), 0);
            stats.Controls.Add(compteurs[i], i, 0);
        }
        page.Controls.Add(stats, 0, 2);

        foreach (var (cle, texte) in new[] { ("tous", "Tous"), ("presents", "Présents"), ("attente", "Pas arrivés"), ("sortis", "Sortis") })
        {
            var puce = new Puce(texte) { Presse = cle == filtre, Margin = new Padding(0, Interface.Px(2), Interface.Px(6), 0) };
            puce.Click += (_, _) =>
            {
                filtre = cle;
                foreach (var p in filtres) p.Presse = p == puce;
                RemplirPointages();
            };
            filtres.Add(puce);
        }
        recherche.TextChanged += (_, _) => RemplirPointages();
        recherche.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down && pointages.Rows.Count > 0) { pointages.Focus(); e.Handled = true; }
            if (e.KeyCode == Keys.Escape) recherche.Clear();
        };
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(CarteAvecGrille(Bandeau([recherche, .. filtres]), pointages, vide), 0, 3);

        pointages.CellPainting += PeindrePointage;
        pointages.CellMouseClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 5 && e.Button == MouseButtons.Left) await Agir(e.RowIndex);
        };
        pointages.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex != 5) await Agir(e.RowIndex); };
        pointages.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || pointages.CurrentRow is null) return;
            e.Handled = true;
            await Agir(pointages.CurrentRow.Index);
        };
        CurseurMain(pointages, 5);
        return page;
    }

    private static void CurseurMain(DataGridView grille, int colonne)
    {
        grille.CellMouseEnter += (_, e) => grille.Cursor = e.ColumnIndex == colonne && e.RowIndex >= 0 ? Cursors.Hand : Cursors.Default;
        grille.CellMouseLeave += (_, _) => grille.Cursor = Cursors.Default;
    }

    private Etat EtatDe(LignePointage p)
    {
        if (!p.Entree.HasValue) return Etat.Attente;
        if (p.Sortie.HasValue) return Etat.Sorti;
        if (tableau is not null && p.Entree.Value.Date < tableau.Heure.Date) return Etat.Oubli;
        return p.EnPause ? Etat.Pause : Etat.Present;
    }

    private static (string Texte, Color Encre, Color Fond, bool Pointille) Apparence(Etat etat) => etat switch
    {
        Etat.Present => ("Présent", Interface.Vert, Interface.VertDoux, false),
        Etat.Pause => ("En pause", Interface.Ambre, Interface.AmbreDoux, false),
        Etat.Sorti => ("Sorti", Color.FromArgb(74, 82, 92), Interface.GrisDoux, false),
        Etat.Oubli => ("Sortie oubliée", Interface.Rouge, Interface.RougeDoux, false),
        _ => ("Pas encore arrivé", Interface.Discret, Color.Transparent, true)
    };

    private (string Texte, Interface.Style Style)? ActionDe(LignePointage p)
    {
        if (admin) return p.PointageId.HasValue ? ("Voir / corriger", Interface.Style.Secondaire) : null;
        return EtatDe(p) switch
        {
            Etat.Attente => ("Entrée", Interface.Style.Entree),
            Etat.Sorti => ("Nouvelle entrée", Interface.Style.Secondaire),
            _ => ("Sortie", Interface.Style.Sortie)
        };
    }

    private void PeindrePointage(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.Graphics is null || pointages.Rows[e.RowIndex].Tag is not int id ||
            !parEmploye.TryGetValue(id, out var personne) || !parPointage.TryGetValue(id, out var ligne)) return;
        if (e.ColumnIndex is not (0 or 1 or 5)) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
        if (e.ColumnIndex == 0) Interface.DessinerPersonne(e.Graphics, e.CellBounds, personne.Nom, personne.Role, Interface.Texte);
        else if (e.ColumnIndex == 1)
        {
            var (texte, encre, fond, pointille) = Apparence(EtatDe(ligne));
            Interface.DessinerPastille(e.Graphics, e.CellBounds, texte, encre, fond, pointille);
        }
        else if (ActionDe(ligne) is { } action)
            Interface.DessinerBoutonCellule(e.Graphics, e.CellBounds, action.Texte, action.Style, admin || hote);
        e.Handled = true;
    }

    private void RemplirPointages()
    {
        if (tableau is null) return;
        var actifsSeuls = tableau.Employes.Where(e => !e.Archive).ToArray();
        var etats = actifsSeuls.ToDictionary(e => e.Id, e => EtatDe(parPointage[e.Id]));
        compteurs[0].Valeur = etats.Values.Count(s => s is Etat.Present or Etat.Oubli);
        compteurs[1].Valeur = etats.Values.Count(s => s == Etat.Pause);
        compteurs[2].Valeur = etats.Values.Count(s => s == Etat.Attente);
        compteurs[3].Valeur = etats.Values.Count(s => s == Etat.Sorti);
        var texte = recherche.Text.Trim();
        var liste = actifsSeuls.Where(e =>
        {
            var s = etats[e.Id];
            var ok = filtre switch
            {
                "presents" => s is Etat.Present or Etat.Pause or Etat.Oubli,
                "attente" => s == Etat.Attente,
                "sortis" => s == Etat.Sorti,
                _ => true
            };
            return ok && (texte.Length == 0 || (e.Nom + " " + e.Role).Contains(texte, StringComparison.CurrentCultureIgnoreCase));
        }).ToArray();
        Interface.Remplir(pointages, liste.Select(e =>
        {
            var p = parPointage[e.Id];
            var oubli = etats[e.Id] == Etat.Oubli;
            return ((object?)e.Id, new object?[]
            {
                e.Nom, "", oubli ? p.Entree?.ToString("dd/MM HH:mm", Interface.Francais) : Interface.Heure(p.Entree),
                Interface.Heure(p.Sortie), p.Entree.HasValue ? Interface.Duree(p.SecondesPayees) : "—", ""
            });
        }));
        vide.Text = actifsSeuls.Length == 0
            ? admin ? "Aucun employé. Ajoute l’équipe dans « Employés »." : "Aucun employé enregistré. Demande à l’administrateur d’ajouter l’équipe."
            : "Aucun employé ne correspond à la recherche.";
        vide.Visible = liste.Length == 0;

        var oublies = actifsSeuls.Where(e => etats[e.Id] == Etat.Oubli).Select(e => (e, parPointage[e.Id])).ToArray();
        oublis.Visible = admin && oublies.Length > 0;
        if (oublis.Visible)
        {
            var titre = oublies.Length > 1 ? $"{oublies.Length} sorties oubliées" : "1 sortie oubliée";
            oublis.Afficher(titre, string.Join(" · ", oublies.Select(o =>
                $"{o.e.Nom}, {o.Item2.Entree!.Value.ToString("dddd dd/MM", Interface.Francais)}")), oublies[0].Item2.PointageId);
        }
    }

    private Task Agir(int index)
    {
        if (index < 0 || index >= pointages.Rows.Count || pointages.Rows[index].Tag is not int id) return Task.CompletedTask;
        var ligne = parPointage.GetValueOrDefault(id);
        if (ligne is null) return Task.CompletedTask;
        if (admin) return ligne.PointageId.HasValue ? Corriger(ligne.PointageId) : Task.CompletedTask;
        if (!hote) return Task.CompletedTask;
        return Pointer(id, EtatDe(ligne) is Etat.Attente or Etat.Sorti);
    }

    private void AfficherHorloge()
    {
        if (tableau is null) return;
        var maintenant = (DateTimeOffset.Now + ecartHorloge).ToOffset(tableau.Heure.Offset);
        horlogeTexte.Text = maintenant.ToString("HH:mm:ss", Interface.Francais);
        dateTexte.Text = Interface.Majuscule(maintenant.ToString("dddd d MMMM yyyy", Interface.Francais));
    }

    // ---------- Vue Employés ----------

    private Control VueEquipe()
    {
        var page = Page(2);
        var ajouter = Interface.Bouton("Ajouter un employé", Interface.Style.Principal, Interface.IconeAjouter);
        ajouter.Margin = Padding.Empty;
        ajouter.Click += async (_, _) => await Fiche(null);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Entete("Employés", sousTitreEquipe, ajouter), 0, 0);
        actifs.Presse = true;
        actifs.Margin = anciens.Margin = new Padding(0, Interface.Px(2), Interface.Px(6), 0);
        actifs.Click += (_, _) => { voirAnciens = false; RemplirEquipe(); };
        anciens.Click += (_, _) => { voirAnciens = true; RemplirEquipe(); };
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(CarteAvecGrille(Bandeau(actifs, anciens), employes, new Label()), 0, 1);
        employes.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.Graphics is null || employes.Rows[e.RowIndex].Tag is not int id ||
                !parEmploye.TryGetValue(id, out var p) || e.ColumnIndex is not (0 or 4)) return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            if (e.ColumnIndex == 0) Interface.DessinerPersonne(e.Graphics, e.CellBounds, p.Nom, p.Role, Interface.Texte);
            else Interface.DessinerBoutonCellule(e.Graphics, e.CellBounds, p.Archive ? "Réintégrer" : "Modifier", Interface.Style.Secondaire);
            e.Handled = true;
        };
        employes.CellMouseClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 4 && e.Button == MouseButtons.Left) await ActionEmploye(e.RowIndex);
        };
        employes.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex != 4) await ActionEmploye(e.RowIndex); };
        employes.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || employes.CurrentRow is null) return;
            e.Handled = true;
            await ActionEmploye(employes.CurrentRow.Index);
        };
        CurseurMain(employes, 4);
        return page;
    }

    private void RemplirEquipe()
    {
        if (tableau is null) return;
        actifs.Presse = !voirAnciens;
        anciens.Presse = voirAnciens;
        var nbAnciens = tableau.Employes.Count(e => e.Archive);
        anciens.Text = nbAnciens > 0 ? $"Anciens employés ({nbAnciens})" : "Anciens employés";
        anciens.Width = TextRenderer.MeasureText(anciens.Text, anciens.Font).Width + Interface.Px(24);
        var nbActifs = tableau.Employes.Length - nbAnciens;
        sousTitreEquipe.Text = $"{nbActifs} employé{(nbActifs > 1 ? "s" : "")} actif{(nbActifs > 1 ? "s" : "")} · le taux horaire est enregistré sur chaque entrée";
        var liste = tableau.Employes.Where(e => e.Archive == voirAnciens).ToArray();
        Interface.Remplir(employes, liste.Select(e => ((object?)e.Id, new object?[]
            { e.Nom, e.Telephone, Interface.Dirhams(e.TauxCentimes ?? 0), e.Pointages.ToString(Interface.Francais), "" })));
        if (employes.Parent?.Controls.OfType<Label>().FirstOrDefault() is { } message)
        {
            message.Text = voirAnciens ? "Aucun ancien employé." : "Aucun employé. Ajoute le premier avec le bouton en haut.";
            message.Visible = liste.Length == 0;
        }
    }

    private Task ActionEmploye(int index)
    {
        if (index < 0 || index >= employes.Rows.Count || employes.Rows[index].Tag is not int id ||
            !parEmploye.TryGetValue(id, out var employe)) return Task.CompletedTask;
        return employe.Archive ? Reintegrer(employe) : Fiche(employe);
    }

    private Task Fiche(Employe? employe) => Executer(async () =>
    {
        using var formulaire = FormulaireSaisie.Employe(employe, fiche => employe is null
            ? client.Envoyer(HttpMethod.Post, "employes", fiche)
            : client.Envoyer(HttpMethod.Put, $"employes/{employe.Id}", fiche));
        var resultat = formulaire.ShowDialog(this);
        if (resultat == DialogResult.OK)
        {
            await Rafraichir();
            notification.Montrer(employe is null ? "Employé ajouté" : "Fiche enregistrée");
        }
        else if (resultat == FormulaireSaisie.Retirer && employe is not null) await Retirer(employe);
    });

    private async Task Retirer(Employe employe)
    {
        var ligne = parPointage.GetValueOrDefault(employe.Id);
        if (ligne?.Entree is not null && ligne.Sortie is null)
        {
            Dialogue.Information(this, "Retrait impossible",
                $"{employe.Nom} est encore pointé. Enregistre sa sortie (ou corrige le pointage) avant de le retirer de l’équipe.");
            return;
        }
        var archiver = employe.Pointages > 0;
        var confirme = archiver
            ? Dialogue.Confirmer(this, $"Archiver {employe.Nom} ?",
                $"{employe.Nom} a {employe.Pointages} pointage{(employe.Pointages > 1 ? "s" : "")}. Sa fiche passe dans « Anciens employés » " +
                "et ses heures restent dans la paie. Tu pourras le réintégrer.", "Archiver", Interface.Style.Danger)
            : Dialogue.Confirmer(this, $"Supprimer {employe.Nom} ?",
                "Aucun pointage n’est enregistré pour cet employé. Sa fiche sera supprimée définitivement.", "Supprimer",
                Interface.Style.Danger);
        if (!confirme) return;
        var retrait = await client.Recevoir<Retrait>(HttpMethod.Post, $"employes/{employe.Id}/retrait");
        await Rafraichir();
        notification.Montrer(retrait.Supprime ? $"{employe.Nom} supprimé" : $"{employe.Nom} archivé · visible dans « Anciens employés »");
    }

    private Task Reintegrer(Employe employe) => Executer(async () =>
    {
        if (!Dialogue.Confirmer(this, $"Réintégrer {employe.Nom} ?", "Il réapparaîtra dans la liste de pointage.", "Réintégrer")) return;
        await client.Envoyer(HttpMethod.Post, $"employes/{employe.Id}/reintegration");
        await Rafraichir();
        notification.Montrer($"{employe.Nom} réintégré");
    });

    // ---------- Vue Paie ----------

    private Control VuePaie()
    {
        var page = Page(3);
        var droite = Interface.Ligne();
        var aujourdHui = DateTime.Today;
        for (var i = 0; i < 24; i++)
        {
            var m = new DateTime(aujourdHui.Year, aujourdHui.Month, 1).AddMonths(-i);
            mois.Items.Add(new MoisChoix(m));
        }
        mois.SelectedIndex = 0;
        mois.SelectedIndexChanged += async (_, _) => await Executer(Rafraichir);
        var exporter = Interface.Bouton("Exporter en CSV", Interface.Style.Principal, Interface.IconeTelecharger);
        exporter.Margin = Padding.Empty;
        exporter.Click += async (_, _) => await Executer(ExporterCsv);
        droite.Controls.AddRange([mois, exporter]);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Entete("Paie mensuelle",
            Interface.TexteSecondaire("Les pointages encore ouverts sont exclus du montant · clique sur un employé pour voir son détail"), droite), 0, 0);
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        var haut = CarteAvecGrille(Bandeau(titreResume), resume);
        haut.Margin = new Padding(0, 0, 0, Interface.Px(16));
        page.Controls.Add(haut, 0, 1);
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        page.Controls.Add(CarteAvecGrille(Bandeau(titreDetail), details), 0, 2);
        foreach (var b in new[] { haut, (Carte)page.GetControlFromPosition(0, 2)! })
            if (b.Controls.OfType<BandeauCarte>().FirstOrDefault() is { } bandeau)
            {
                bandeau.Height = Interface.Px(44);
                bandeau.Controls[0].Controls[0].Margin = new Padding(0, Interface.Px(2), 0, 0);
            }

        resume.SelectionChanged += (_, _) =>
        {
            if (!remplissage && resume.CurrentRow?.Tag is int id && id != employePaie) { employePaie = id; AfficherDetails(); }
        };
        resume.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.Graphics is null || e.ColumnIndex is not (0 or 3 or 4) || rapport is null) return;
            var ligne = resume.Rows[e.RowIndex];
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            if (ligne.Tag is not int id)
            {
                if (e.ColumnIndex is 0 or 3)
                    TextRenderer.DrawText(e.Graphics, e.FormattedValue?.ToString(), Interface.PoliceGras,
                        Rectangle.Inflate(e.CellBounds, -Interface.Px(12), 0), Interface.Texte,
                        TextFormatFlags.VerticalCenter | (e.ColumnIndex == 3 ? TextFormatFlags.Right : TextFormatFlags.Left));
                e.Handled = true;
                return;
            }
            var personne = rapport.Employes.First(p => p.Id == id);
            var total = rapport.Totaux.First(t => t.EmployeId == id);
            if (e.ColumnIndex == 0)
                Interface.DessinerPersonne(e.Graphics, e.CellBounds, personne.Nom, personne.Archive ? personne.Role + " · ancien" : personne.Role, Interface.Texte);
            else if (e.ColumnIndex == 3)
                TextRenderer.DrawText(e.Graphics, e.FormattedValue?.ToString(), Interface.PoliceGras,
                    Rectangle.Inflate(e.CellBounds, -Interface.Px(10), 0), Interface.Texte, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            else if (total.Incomplets > 0)
                Interface.DessinerPastille(e.Graphics, e.CellBounds, $"{total.Incomplets} ouvert{(total.Incomplets > 1 ? "s" : "")}",
                    Interface.Rouge, Interface.RougeDoux);
            else Interface.DessinerPastille(e.Graphics, e.CellBounds, "Complet", Interface.Vert, Interface.VertDoux);
            e.Handled = true;
        };

        details.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.Graphics is null || e.ColumnIndex is not (2 or 6) || details.Rows[e.RowIndex].Tag is not LigneMensuelle l) return;
            if (e.ColumnIndex == 2 && l.Sortie.HasValue) return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            if (e.ColumnIndex == 2) Interface.DessinerPastille(e.Graphics, e.CellBounds, "À compléter", Interface.Rouge, Interface.RougeDoux);
            else Interface.DessinerBoutonCellule(e.Graphics, e.CellBounds, l.Corrige ? "Corrigé · voir" : "Corriger", Interface.Style.Secondaire);
            e.Handled = true;
        };
        details.CellMouseClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 6 && details.Rows[e.RowIndex].Tag is LigneMensuelle l) await Corriger(l.PointageId);
        };
        details.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && details.Rows[e.RowIndex].Tag is LigneMensuelle l) await Corriger(l.PointageId);
        };
        CurseurMain(details, 6);
        return page;
    }

    private string MoisChoisi() => ((MoisChoix)mois.SelectedItem!).Cle;

    private void RemplirPaie()
    {
        if (rapport is null) return;
        titreResume.Text = "Récapitulatif · " + mois.SelectedItem;
        var avecLignes = rapport.Lignes.Select(l => l.EmployeId).ToHashSet();
        var personnes = rapport.Employes.Where(e => !e.Archive || avecLignes.Contains(e.Id)).ToArray();
        var totaux = rapport.Totaux.ToDictionary(t => t.EmployeId);
        if (employePaie is null || personnes.All(p => p.Id != employePaie)) employePaie = personnes.FirstOrDefault()?.Id;
        var lignes = personnes.Select(e => ((object?)e.Id, new object?[]
        {
            e.Nom, Interface.Duree(totaux[e.Id].SecondesPayees), Interface.Dirhams(e.TauxCentimes ?? 0),
            Interface.Dirhams(totaux[e.Id].MontantCentimes), ""
        })).ToList();
        lignes.Add((null, new object?[]
        {
            "Total équipe", Interface.Duree(personnes.Sum(p => totaux[p.Id].SecondesPayees)), "",
            Interface.Dirhams(personnes.Sum(p => totaux[p.Id].MontantCentimes)), ""
        }));
        remplissage = true;
        try { Interface.Remplir(resume, lignes); }
        finally { remplissage = false; }
        var totalLigne = resume.Rows[^1];
        totalLigne.DefaultCellStyle.BackColor = totalLigne.DefaultCellStyle.SelectionBackColor = Color.FromArgb(251, 251, 252);
        totalLigne.DefaultCellStyle.Font = Interface.PoliceGras;
        var choix = resume.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => Equals(r.Tag, employePaie));
        remplissage = true;
        try { if (choix is not null) resume.CurrentCell = choix.Cells[0]; }
        finally { remplissage = false; }
        AfficherDetails();
    }

    private void AfficherDetails()
    {
        if (rapport is null || moisCharge != MoisChoisi() || employePaie is not int id ||
            rapport.Employes.FirstOrDefault(e => e.Id == id) is not { } personne)
        {
            titreDetail.Text = "Détail";
            details.Rows.Clear();
            return;
        }
        titreDetail.Text = "Détail · " + personne.Nom;
        details.Rows.Clear();
        foreach (var l in rapport.Lignes.Where(l => l.EmployeId == id))
        {
            var index = details.Rows.Add(
                Interface.Majuscule(l.Date.ToString("ddd dd/MM", Interface.Francais)), Interface.Heure(l.Entree),
                l.Sortie.HasValue ? Interface.Heure(l.Sortie) : "",
                l.Sortie.HasValue ? Interface.Duree(l.SecondesPause) : "—",
                l.Sortie.HasValue ? Interface.Duree(l.SecondesPayees) : "—",
                l.Sortie.HasValue ? Interface.Dirhams(MontantLigne(l)) : "—", "");
            details.Rows[index].Tag = l;
        }
        details.ClearSelection();
    }

    private static long MontantLigne(LigneMensuelle l) => ((long)l.SecondesPayees * l.TauxCentimes + 1800) / 3600;

    private async Task ExporterCsv()
    {
        if (rapport is null || moisCharge != MoisChoisi()) await Rafraichir();
        if (rapport is null) return;
        using var dialogue = new SaveFileDialog
        {
            Title = "Exporter la paie", Filter = "Fichier CSV (*.csv)|*.csv", FileName = $"atinox-paie-{moisCharge}.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), OverwritePrompt = true
        };
        if (dialogue.ShowDialog(this) != DialogResult.OK) return;
        var employesParId = rapport.Employes.ToDictionary(e => e.Id);
        var csv = new StringBuilder();
        void Ligne(params string[] valeurs) => csv.Append(string.Join(';', valeurs.Select(Cellule))).Append("\r\n");
        Ligne("Employé", "Rôle", "Jour", "Entrée", "Sortie", "Pause déduite (min)", "Temps payé (h)", "Taux (DH/h)", "Montant (DH)", "État");
        var nombre = 0;
        foreach (var l in rapport.Lignes.OrderBy(l => l.Date).ThenBy(l => l.Entree))
        {
            var p = employesParId[l.EmployeId];
            var ferme = l.Sortie.HasValue;
            Ligne(p.Nom, p.Role, l.Date.ToString("dd/MM/yyyy", Interface.Francais), Interface.Heure(l.Entree),
                ferme ? Interface.Heure(l.Sortie) : "",
                ferme ? Math.Round(l.SecondesPause / 60m).ToString(Interface.Francais) : "",
                ferme ? (l.SecondesPayees / 3600m).ToString("0.00", Interface.Francais) : "",
                (l.TauxCentimes / 100m).ToString("0.00", Interface.Francais),
                ferme ? (MontantLigne(l) / 100m).ToString("0.00", Interface.Francais) : "",
                ferme ? l.Corrige ? "Corrigé" : "Complet" : "Ouvert, exclu");
            nombre++;
        }
        await File.WriteAllTextAsync(dialogue.FileName, csv.ToString(), new UTF8Encoding(true));
        notification.Montrer($"Export CSV enregistré · {nombre} ligne{(nombre > 1 ? "s" : "")}");
    }

    private static string Cellule(string valeur)
    {
        // Empêche Excel d’interpréter un nom comme une formule.
        if (valeur.Length > 0 && "=+-@\t\r".Contains(valeur[0])) valeur = "'" + valeur;
        return "\"" + valeur.Replace("\"", "\"\"") + "\"";
    }

    // ---------- Vue Corrections ----------

    private Control VueJournal()
    {
        var page = Page(2);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Entete("Journal des corrections",
            Interface.TexteSecondaire("Chaque correction est conservée avec son motif et les heures d’origine. Rien ne peut être effacé."), null), 0, 0);
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var message = new Label();
        page.Controls.Add(CarteAvecGrille(null, journal, message), 0, 1);
        message.Text = "Aucune correction pour l’instant. Corrige un pointage depuis « Aujourd’hui » ou « Paie mensuelle ».";
        journal.Columns[2].DefaultCellStyle.ForeColor = Interface.Discret;
        journal.Columns[4].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        journal.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 2 || e.Graphics is null) return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            using var barre = new Font(Interface.Police, FontStyle.Strikeout);
            TextRenderer.DrawText(e.Graphics, e.FormattedValue?.ToString(), barre, Rectangle.Inflate(e.CellBounds, -Interface.Px(10), 0),
                Interface.Discret, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        };
        journal.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && journal.Rows[e.RowIndex].Tag is int id) await Corriger(id);
        };
        return page;
    }

    private async Task ChargerJournal()
    {
        corrections = await client.Lire<LigneJournal[]>("corrections");
        if (navigation.TryGetValue(Vue.Journal, out var element)) element.Compte = corrections.Length;
        static string Plage(DateTimeOffset entree, DateTimeOffset? sortie) =>
            entree.ToString("dd/MM HH:mm", Interface.Francais) + " → " + (sortie?.ToString(
                sortie.Value.Date == entree.Date ? "HH:mm" : "dd/MM HH:mm", Interface.Francais) ?? "ouvert");
        Interface.Remplir(journal, corrections.Select(c => ((object?)c.PointageId, new object?[]
        {
            Interface.Horodatage(c.Date), c.Nom, Plage(c.AncienneEntree, c.AncienneSortie), Plage(c.NouvelleEntree, c.NouvelleSortie), c.Motif
        })));
        if (journal.Parent?.Controls.OfType<Label>().FirstOrDefault() is { } message) message.Visible = corrections.Length == 0;
    }

    // ---------- Vue Réglages ----------

    private Control VueReglages()
    {
        var page = Page(2);
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(Entete("Réglages", Interface.TexteSecondaire("Les nouveaux réglages s’appliquent aux prochaines entrées"), null), 0, 0);
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var deux = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, Padding = Padding.Empty };
        deux.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        deux.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        deux.RowStyles.Add(new RowStyle(SizeType.Absolute, Interface.Px(300)));
        page.Controls.Add(deux, 0, 1);

        var corpsPause = Corps();
        var ligne = Interface.Ligne();
        var colDebut = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 0, Interface.Px(16), 0) };
        colDebut.Controls.Add(Interface.Etiquette("Début (HH:mm)"));
        colDebut.Controls.Add(heurePause);
        var colDuree = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = Padding.Empty };
        colDuree.Controls.Add(Interface.Etiquette("Durée"));
        colDuree.Controls.Add(minutesPause);
        ligne.Controls.AddRange([colDebut, colDuree]);
        corpsPause.Controls.Add(ligne);
        var aide = Interface.TexteSecondaire("Seul le temps passé pendant la pause est déduit. Un employé parti avant la pause ne perd aucune minute.", 380);
        aide.Font = Interface.PolicePetite;
        aide.Margin = new Padding(0, Interface.Px(12), 0, Interface.Px(14));
        corpsPause.Controls.Add(aide);
        var sauver = Interface.Bouton("Enregistrer", Interface.Style.Principal);
        corpsPause.Controls.Add(sauver);
        sauver.Click += async (_, _) => await Executer(async () =>
        {
            if (!reglageCharge) throw new InvalidOperationException("Les réglages ne sont pas encore chargés.");
            await client.Envoyer(HttpMethod.Put, "pause", new Pause(heurePause.Text.Trim(), (int)minutesPause.SelectedItem!));
            notification.Montrer("Pause enregistrée");
        });
        var c1 = CarteCorps("Pause quotidienne", corpsPause);
        c1.Margin = new Padding(0, 0, Interface.Px(8), 0);
        deux.Controls.Add(c1, 0, 0);

        var corpsConnexion = Corps();
        corpsConnexion.Controls.Add(Interface.Etiquette("Adresse du PC hôte"));
        corpsConnexion.Controls.Add(adresses);
        corpsConnexion.Controls.Add(Interface.Etiquette("Code de connexion"));
        code.Multiline = true;
        code.Height = Interface.Px(44);
        corpsConnexion.Controls.Add(code);
        var aideCode = Interface.TexteSecondaire("À saisir une seule fois sur le PC administrateur.", 380);
        aideCode.Font = Interface.PolicePetite;
        aideCode.Margin = new Padding(0, Interface.Px(6), 0, Interface.Px(14));
        corpsConnexion.Controls.Add(aideCode);
        var boutons = Interface.Ligne();
        var copier = Interface.Bouton("Copier le code");
        copier.Click += (_, _) =>
        {
            if (code.Text.Length == 0) return;
            Clipboard.SetText(code.Text);
            notification.Montrer("Code copié");
        };
        var actualiser = Interface.Bouton("Actualiser");
        actualiser.Click += async (_, _) => await Executer(ChargerAdresse);
        boutons.Controls.AddRange([copier, actualiser]);
        corpsConnexion.Controls.Add(boutons);
        var c2 = CarteCorps("Connexion du PC administrateur", corpsConnexion);
        c2.Margin = new Padding(Interface.Px(8), 0, 0, 0);
        deux.Controls.Add(c2, 1, 0);
        return page;
    }

    private static FlowLayoutPanel Corps() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Interface.Surface,
        Padding = new Padding(Interface.Px(18), Interface.Px(6), Interface.Px(18), Interface.Px(12)), AutoScroll = true
    };

    private static Carte CarteCorps(string titre, Control corps)
    {
        var carte = new Carte { Dock = DockStyle.Fill };
        carte.Controls.Add(corps);
        var libelle = new Label { Text = titre, AutoSize = true, Font = Interface.PoliceSection, Margin = new Padding(0, Interface.Px(2), 0, 0) };
        var bandeau = Bandeau(libelle);
        bandeau.Height = Interface.Px(44);
        carte.Controls.Add(bandeau);
        return carte;
    }

    private async Task ChargerAdresse()
    {
        var info = await client.Lire<ConnexionBureau>("connexion");
        adresses.Text = info.Adresses.Length == 0 ? "Aucune adresse réseau active" : string.Join("   ", info.Adresses);
        code.Text = string.Join(" ", info.Code.Chunk(4).Select(c => new string(c)));
    }

    // ---------- Données ----------

    private async Task Executer(Func<Task> action, bool automatique = false)
    {
        if (occupe) return;
        occupe = true;
        try
        {
            await action();
            Connecte(true);
        }
        catch (ApiException erreur) when (erreur.Statut == HttpStatusCode.Unauthorized)
        {
            Interface.Alerte(this, erreur);
            fermerApres = true;
        }
        catch (Exception erreur)
        {
            if (erreur is HoteInjoignable) Connecte(false);
            if (!automatique) Interface.Alerte(this, erreur);
        }
        finally
        {
            occupe = false;
            if (fermerApres) Close();
        }
    }

    private void Connecte(bool ok)
    {
        point.Ok = ok;
        connexion.Text = ok ? $"Connecté · {(hote ? "PC hôte" : "réseau")} · {DateTime.Now:HH:mm:ss}" : "PC hôte injoignable";
    }

    private async Task Rafraichir()
    {
        switch (vue)
        {
            case Vue.Reglages:
                if (!reglageCharge)
                {
                    var pause = await client.Lire<Pause>("pause");
                    heurePause.Text = pause.Debut;
                    minutesPause.Items.Clear();
                    foreach (var m in new[] { 15, 30, 45, 60, 75, 90, 120, 180, 240 }.Append(pause.Minutes).Distinct().Order())
                        minutesPause.Items.Add(m);
                    minutesPause.FormatString = "0 min";
                    minutesPause.SelectedItem = pause.Minutes;
                    reglageCharge = true;
                    await ChargerAdresse();
                }
                return;
            case Vue.Paie:
                var demande = MoisChoisi();
                var lu = await client.Lire<Rapport>($"rapport?mois={demande}");
                if (MoisChoisi() != demande) return;
                rapport = lu;
                moisCharge = demande;
                RemplirPaie();
                return;
            case Vue.Journal:
                await ChargerJournal();
                return;
            default:
                tableau = await client.Lire<Tableau>("tableau");
                ecartHorloge = tableau.Heure - DateTimeOffset.Now;
                parEmploye = tableau.Employes.ToDictionary(e => e.Id);
                parPointage = tableau.Pointages.ToDictionary(p => p.EmployeId);
                AfficherHorloge();
                RemplirPointages();
                if (admin) RemplirEquipe();
                return;
        }
    }

    private Task Pointer(int id, bool entrer) => Executer(async () =>
    {
        if (!parEmploye.TryGetValue(id, out var personne)) return;
        var action = entrer ? "entree" : "sortie";
        var heure = (DateTimeOffset.Now + ecartHorloge).ToString("HH:mm", Interface.Francais);
        var confirme = Dialogue.Confirmer(this, entrer ? "Enregistrer l’entrée ?" : "Enregistrer la sortie ?",
            $"{personne.Nom} · {heure}, à l’heure du PC hôte. Seul l’administrateur pourra corriger ce pointage.",
            entrer ? "Confirmer l’entrée" : "Confirmer la sortie", entrer ? Interface.Style.Entree : Interface.Style.Principal);
        if (!confirme) return;
        await client.Envoyer(HttpMethod.Post, $"pointage/{id}/{action}");
        await Rafraichir();
        notification.Montrer($"{(entrer ? "Entrée" : "Sortie")} enregistrée · {personne.Nom}");
    });

    private Task Corriger(int? id) => Executer(async () =>
    {
        if (!id.HasValue) return;
        var detail = await client.Lire<PointageDetail>($"pointage/{id.Value}");
        var nom = parEmploye.GetValueOrDefault(detail.Pointage.EmployeId)?.Nom
            ?? rapport?.Employes.FirstOrDefault(e => e.Id == detail.Pointage.EmployeId)?.Nom ?? "Employé";
        using var formulaire = FormulaireSaisie.Corriger(detail, nom,
            correction => client.Envoyer(HttpMethod.Put, $"pointage/{id.Value}", correction));
        if (formulaire.ShowDialog(this) != DialogResult.OK) return;
        await Rafraichir();
        if (admin) await ChargerJournal();
        notification.Montrer("Correction enregistrée · visible dans le journal");
    });
}

internal sealed record MoisChoix(DateTime Debut)
{
    public string Cle => Debut.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public override string ToString() => Interface.Majuscule(Debut.ToString("MMMM yyyy", Interface.Francais));
}

/// <summary>Barre latérale claire avec une bordure à droite.</summary>
internal sealed class BarreLaterale : Panel
{
    public BarreLaterale()
    {
        BackColor = Interface.Laterale;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var trait = new Pen(Interface.Bordure);
        e.Graphics.DrawLine(trait, Width - 1, 0, Width - 1, Height);
        var pied = Controls.OfType<TableLayoutPanel>().FirstOrDefault();
        if (pied is not null) e.Graphics.DrawLine(trait, Interface.Px(22), pied.Top, Width - Interface.Px(22), pied.Top);
    }
}

/// <summary>Élément de navigation : icône, libellé, compteur facultatif, barre d’accent si actif.</summary>
internal sealed class ElementNav : Control
{
    private readonly string icone;
    private bool actif, survol;
    private int compte;
    public bool Actif { get => actif; set { actif = value; Invalidate(); } }
    public int Compte { get => compte; set { compte = value; Invalidate(); } }

    public ElementNav(string texte, string icone)
    {
        this.icone = icone;
        Text = texte;
        AccessibleName = texte;
        AccessibleRole = AccessibleRole.PageTab;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        Height = Interface.Px(38);
        Margin = new Padding(0, 0, 0, Interface.Px(2));
        Cursor = Cursors.Hand;
        Font = Interface.Police;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { survol = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { survol = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Interface.Laterale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var zone = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        if (actif || survol)
        {
            using var fond = new SolidBrush(actif ? Interface.AccentDoux : Color.FromArgb(238, 241, 244));
            using var chemin = Interface.Arrondi(zone, Interface.Px(6));
            g.FillPath(fond, chemin);
        }
        if (actif)
        {
            using var barre = new SolidBrush(Interface.Accent);
            using var chemin = Interface.Arrondi(new RectangleF(0, Interface.Px(9), Interface.Px(3), Height - Interface.Px(18)), 1.5f);
            g.FillPath(barre, chemin);
        }
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(Interface.Accent, 2);
            using var chemin = Interface.Arrondi(new RectangleF(1, 1, Width - 2, Height - 2), Interface.Px(6));
            g.DrawPath(focus, chemin);
        }
        var encre = actif ? Interface.Accent : Color.FromArgb(51, 58, 66);
        TextRenderer.DrawText(g, icone, Interface.Icones, new Rectangle(Interface.Px(10), 0, Interface.Px(20), Height), encre,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, actif ? new Font(Font, FontStyle.Bold) : Font,
            new Rectangle(Interface.Px(40), 0, Width - Interface.Px(80), Height), encre, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (compte > 0)
        {
            var texte = compte.ToString(Interface.Francais);
            var taille = TextRenderer.MeasureText(g, texte, Interface.PolicePetiteGras, Size.Empty, TextFormatFlags.NoPadding);
            var badge = new RectangleF(Width - Interface.Px(10) - taille.Width - Interface.Px(14), (Height - Interface.Px(20)) / 2f,
                taille.Width + Interface.Px(14), Interface.Px(20));
            using var fond = new SolidBrush(Interface.GrisDoux);
            using var chemin = Interface.Arrondi(badge, Interface.Px(10));
            g.FillPath(fond, chemin);
            TextRenderer.DrawText(g, texte, Interface.PolicePetiteGras, Rectangle.Round(badge), Interface.Secondaire,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Point vert (connecté) ou rouge (injoignable) avec un halo.</summary>
internal sealed class Pastille : Control
{
    private bool ok = true;
    public bool Ok { get => ok; set { ok = value; Invalidate(); } }

    public Pastille()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(Interface.Px(14), Interface.Px(14));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Interface.Laterale);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var halo = new SolidBrush(ok ? Interface.VertDoux : Interface.RougeDoux);
        using var coeur = new SolidBrush(ok ? Interface.Vert : Interface.Rouge);
        e.Graphics.FillEllipse(halo, 0, 0, Width - 1, Height - 1);
        var d = Width * 0.55f;
        e.Graphics.FillEllipse(coeur, (Width - d) / 2, (Height - d) / 2, d, d);
    }
}

/// <summary>Carte compteur du jour : pastille, libellé, nombre.</summary>
internal sealed class Compteur : Control
{
    private readonly Color? couleur;
    private int valeur;
    public int Valeur { get => valeur; set { if (valeur == value) return; valeur = value; Invalidate(); } }

    public Compteur(string libelle, Color? couleur)
    {
        this.couleur = couleur;
        Text = libelle;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleRole = AccessibleRole.StaticText;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Interface.Fond);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var chemin = Interface.Arrondi(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), Interface.Px(6)))
        {
            using var fond = new SolidBrush(Interface.Surface);
            using var bord = new Pen(Interface.Bordure);
            g.FillPath(fond, chemin);
            g.DrawPath(bord, chemin);
        }
        var x = Interface.Px(14);
        var carre = new RectangleF(x, Interface.Px(17), Interface.Px(8), Interface.Px(8));
        if (couleur is { } c) { using var p = new SolidBrush(c); g.FillRectangle(p, carre); }
        else { using var p = new Pen(Interface.Discret) { DashStyle = DashStyle.Dash }; g.DrawRectangle(p, carre.X, carre.Y, carre.Width, carre.Height); }
        TextRenderer.DrawText(g, Text, Interface.PolicePetite, new Point(x + Interface.Px(15), Interface.Px(12)), Interface.Secondaire);
        TextRenderer.DrawText(g, valeur.ToString(Interface.Francais), Interface.PoliceChiffre, new Point(x - Interface.Px(3), Interface.Px(30)), Interface.Texte);
        AccessibleName = $"{Text} : {valeur}";
    }
}

/// <summary>Bandeau ambre des sorties oubliées, avec un bouton « Corriger ».</summary>
internal sealed class Avertissement : Panel
{
    private readonly Label texte = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = Color.FromArgb(95, 66, 0), AutoEllipsis = true };
    private readonly Button bouton = Interface.Bouton("Corriger");
    public int? PointageId { get; private set; }
    public event EventHandler? Corriger;

    public Avertissement()
    {
        Anchor = AnchorStyles.Left | AnchorStyles.Right;
        Height = Interface.Px(48);
        BackColor = Interface.AmbreDoux;
        Margin = new Padding(0, 0, 0, Interface.Px(16));
        Padding = new Padding(Interface.Px(14), Interface.Px(7), Interface.Px(8), Interface.Px(7));
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        bouton.Dock = DockStyle.Right;
        bouton.Margin = Padding.Empty;
        bouton.Click += (_, _) => Corriger?.Invoke(this, EventArgs.Empty);
        Controls.Add(texte);
        Controls.Add(bouton);
    }

    public void Afficher(string titre, string detail, int? pointage)
    {
        texte.Text = $"{titre}  ·  {detail}";
        PointageId = pointage;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width <= 0 || Height <= 0) return;
        using var chemin = Interface.Arrondi(new RectangleF(0, 0, Width, Height), Interface.Px(7));
        Region = new Region(chemin);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var chemin = Interface.Arrondi(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), Interface.Px(6));
        using var bord = new Pen(Color.FromArgb(239, 217, 163));
        e.Graphics.DrawPath(bord, chemin);
    }
}

/// <summary>Message bref en bas de la fenêtre (« Entrée enregistrée… »), qui disparaît seul.</summary>
internal sealed class Notification : Control
{
    private readonly System.Windows.Forms.Timer delai = new() { Interval = 2800 };

    public Notification()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Visible = false;
        Font = Interface.Police;
        AccessibleRole = AccessibleRole.Alert;
        delai.Tick += (_, _) => { delai.Stop(); Visible = false; };
    }

    public void Montrer(string message)
    {
        Text = message;
        AccessibleName = message;
        var taille = TextRenderer.MeasureText(message, Font);
        Size = new Size(taille.Width + Interface.Px(52), Interface.Px(42));
        if (Parent is { } parent)
            Location = new Point((parent.ClientSize.Width - Width) / 2, parent.ClientSize.Height - Height - Interface.Px(26));
        Anchor = AnchorStyles.Bottom;
        Visible = true;
        BringToFront();
        delai.Stop();
        delai.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Interface.Fond);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var chemin = Interface.Arrondi(new RectangleF(0, 0, Width - 1, Height - 1), Interface.Px(8)))
        using (var fond = new SolidBrush(Interface.Texte))
            g.FillPath(fond, chemin);
        var d = Interface.Px(18);
        var rond = new Rectangle(Interface.Px(14), (Height - d) / 2, d, d);
        using (var vert = new SolidBrush(Color.FromArgb(47, 174, 107))) g.FillEllipse(vert, rond);
        TextRenderer.DrawText(g, "", new Font(Interface.Icones.FontFamily, 7.5f), rond, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(rond.Right + Interface.Px(10), 0, Width, Height), Color.White,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) delai.Dispose();
        base.Dispose(disposing);
    }
}
