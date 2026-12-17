using System.Drawing.Drawing2D;
using System.Globalization;

namespace Atinox.Bureau;

/// <summary>Thème visuel validé (référence : Apercu/Atinox-Nouveau-Style.html).</summary>
internal static class Interface
{
    public static readonly Color Fond = Color.FromArgb(243, 244, 246);
    public static readonly Color Surface = Color.White;
    public static readonly Color Laterale = Color.FromArgb(250, 251, 252);
    public static readonly Color Bordure = Color.FromArgb(226, 229, 233);
    public static readonly Color BordureForte = Color.FromArgb(207, 212, 218);
    public static readonly Color LigneGrille = Color.FromArgb(238, 240, 242);
    public static readonly Color Texte = Color.FromArgb(27, 31, 36);
    public static readonly Color Secondaire = Color.FromArgb(95, 102, 112);
    public static readonly Color Discret = Color.FromArgb(138, 145, 154);
    public static readonly Color Accent = Color.FromArgb(14, 90, 138);
    public static readonly Color AccentSurvol = Color.FromArgb(11, 74, 114);
    public static readonly Color AccentDoux = Color.FromArgb(232, 240, 247);
    public static readonly Color Vert = Color.FromArgb(26, 127, 75);
    public static readonly Color VertDoux = Color.FromArgb(230, 244, 236);
    public static readonly Color Ambre = Color.FromArgb(143, 95, 0);
    public static readonly Color AmbreDoux = Color.FromArgb(251, 241, 217);
    public static readonly Color Rouge = Color.FromArgb(180, 35, 24);
    public static readonly Color RougeDoux = Color.FromArgb(253, 236, 234);
    public static readonly Color GrisDoux = Color.FromArgb(238, 240, 242);
    public static readonly Color Survol = Color.FromArgb(244, 246, 248);

    private static readonly string Famille = FontFamily.Families.Any(f => f.Name == "Segoe UI Variable Text")
        ? "Segoe UI Variable Text" : "Segoe UI";
    public static readonly Font Police = new(Famille, 10f);
    public static readonly Font PoliceGras = new(Famille, 10f, FontStyle.Bold);
    public static readonly Font PolicePetite = new(Famille, 9f);
    public static readonly Font PolicePetiteGras = new(Famille, 9f, FontStyle.Bold);
    public static readonly Font PoliceTitre = new("Segoe UI Semibold", 16.5f);
    public static readonly Font PoliceSection = new("Segoe UI Semibold", 11f);
    public static readonly Font PoliceChiffre = new("Segoe UI Semibold", 18f);
    public static readonly Font PoliceHorloge = new("Segoe UI Semibold", 22f);
    public static readonly Font PoliceCode = new("Consolas", 9.5f);
    public static readonly Font Icones = new(FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons")
        ? "Segoe Fluent Icons" : "Segoe MDL2 Assets", 11f);

    public const string IconeHorloge = "", IconeEquipe = "", IconePaie = "",
        IconeJournal = "", IconeReglages = "", IconeAjouter = "",
        IconeTelecharger = "", IconeRecherche = "";

    public static float Echelle { get; private set; } = 1f;
    public static int Px(int valeur) => (int)Math.Round(valeur * Echelle);

    public static void Demarrer()
    {
        using var ecran = Graphics.FromHwnd(IntPtr.Zero);
        Echelle = ecran.DpiX / 96f;
    }

    public static void Fenetre(Form form, string titre, Size taille)
    {
        form.Text = titre;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.AutoScaleMode = AutoScaleMode.None;
        form.ClientSize = new Size(Px(taille.Width), Px(taille.Height));
        form.BackColor = Fond;
        form.ForeColor = Texte;
        form.Font = Police;
    }

    public static Label Titre(string texte) => new()
    {
        Text = texte, AutoSize = true, Font = PoliceTitre, ForeColor = Texte, Margin = Padding.Empty
    };

    public static Label TexteSecondaire(string texte, int largeurMax = 0) => new()
    {
        Text = texte, AutoSize = true, ForeColor = Secondaire, Margin = new Padding(0, Px(2), 0, Px(2)),
        MaximumSize = largeurMax > 0 ? new Size(Px(largeurMax), 0) : Size.Empty
    };

    public static Label Etiquette(string texte) => new()
    {
        Text = texte, AutoSize = true, Font = PolicePetiteGras, ForeColor = Color.FromArgb(59, 67, 77),
        Margin = new Padding(0, Px(10), 0, Px(4))
    };

    public enum Style { Secondaire, Principal, Entree, Sortie, Danger }

    public static Button Bouton(string texte, Style style = Style.Secondaire, string? icone = null)
    {
        var bouton = new Bouton(style) { Text = texte, Icone = icone };
        bouton.Margin = new Padding(0, 0, Px(8), 0);
        return bouton;
    }

    public static FlowLayoutPanel Ligne() => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
        Margin = Padding.Empty, Padding = Padding.Empty, BackColor = Color.Transparent
    };

    public static TextBox Champ(Control panneau, string libelle, string valeur = "",
        int largeur = 340, bool secret = false, int limite = 120)
    {
        panneau.Controls.Add(Etiquette(libelle));
        var champ = new TextBox { Text = valeur, Width = Px(largeur), UseSystemPasswordChar = secret,
            MaxLength = limite, AccessibleName = libelle, Margin = new Padding(0, 0, 0, Px(2)),
            BorderStyle = BorderStyle.FixedSingle, Font = Police };
        panneau.Controls.Add(champ);
        return champ;
    }

    public static DataGridView Grille(params (string Nom, int Poids, bool Droite)[] colonnes)
    {
        var grille = new GrilleDouce
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, AllowUserToResizeRows = false, AllowUserToResizeColumns = false,
            MultiSelect = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Surface,
            BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            GridColor = LigneGrille, EnableHeadersVisualStyles = false, Font = Police,
            ColumnHeadersHeight = Px(36), ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            StandardTab = true
        };
        grille.RowTemplate.Height = Px(52);
        var entete = grille.ColumnHeadersDefaultCellStyle;
        entete.BackColor = Color.FromArgb(251, 251, 252);
        entete.ForeColor = Secondaire;
        entete.SelectionBackColor = entete.BackColor;
        entete.SelectionForeColor = Secondaire;
        entete.Font = PolicePetiteGras;
        entete.Padding = new Padding(Px(10), 0, Px(10), 0);
        var cellule = grille.DefaultCellStyle;
        cellule.ForeColor = Texte;
        cellule.BackColor = Surface;
        cellule.SelectionBackColor = AccentDoux;
        cellule.SelectionForeColor = Texte;
        cellule.Padding = new Padding(Px(10), 0, Px(10), 0);
        foreach (var (nom, poids, droite) in colonnes)
        {
            var colonne = new DataGridViewTextBoxColumn { HeaderText = nom, FillWeight = poids,
                SortMode = DataGridViewColumnSortMode.NotSortable, MinimumWidth = Px(60) };
            if (droite)
            {
                colonne.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                colonne.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            grille.Columns.Add(colonne);
        }
        return grille;
    }

    public static void Remplir(DataGridView grille, IEnumerable<(object? Id, object?[] Valeurs)> lignes)
    {
        var selection = grille.CurrentRow?.Tag;
        var haut = grille.FirstDisplayedScrollingRowIndex;
        grille.SuspendLayout();
        try
        {
            grille.Rows.Clear();
            DataGridViewRow? choix = null;
            foreach (var (id, valeurs) in lignes)
            {
                var ligne = grille.Rows[grille.Rows.Add(valeurs)];
                ligne.Tag = id;
                if (id is not null && Equals(id, selection) && choix is null) choix = ligne;
            }
            if (choix is not null) grille.CurrentCell = choix.Cells[0];
            else grille.ClearSelection();
            if (haut > 0 && haut < grille.Rows.Count) grille.FirstDisplayedScrollingRowIndex = haut;
        }
        finally { grille.ResumeLayout(); }
    }

    public static string Duree(int secondes)
    {
        var duree = TimeSpan.FromSeconds(Math.Max(0, secondes));
        return $"{(long)duree.TotalHours} h {duree.Minutes:00}";
    }

    public static string Dirhams(long centimes) =>
        (centimes / 100m).ToString("#,##0.00", Francais).Replace(' ', ' ').Replace(' ', ' ') + " DH";

    public static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    public static string Heure(DateTimeOffset? instant) => instant?.ToString("HH:mm", Francais) ?? "—";

    public static string Horodatage(DateTimeOffset? instant) =>
        instant?.ToString("dd/MM/yyyy HH:mm", Francais) ?? "—";

    public static string Majuscule(string texte) =>
        texte.Length == 0 ? texte : char.ToUpper(texte[0], Francais) + texte[1..];

    public static string Initiales(string nom)
    {
        var mots = nom.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(mots.Take(2).Select(m => char.ToUpper(m[0], Francais)));
    }

    /// <summary>Première couleur de fond opaque en remontant les parents.</summary>
    public static Color FondDe(Control controle)
    {
        for (var c = controle.Parent; c is not null; c = c.Parent)
            if (c.BackColor.A == 255) return c.BackColor;
        return Fond;
    }

    public static void Alerte(IWin32Window fenetre, Exception erreur) =>
        Dialogue.Information(fenetre, "Atinox", erreur.Message);

    public static GraphicsPath Arrondi(RectangleF zone, float rayon)
    {
        var chemin = new GraphicsPath();
        var d = Math.Min(rayon * 2, Math.Min(zone.Width, zone.Height));
        if (d <= 0) { chemin.AddRectangle(zone); return chemin; }
        chemin.AddArc(zone.X, zone.Y, d, d, 180, 90);
        chemin.AddArc(zone.Right - d, zone.Y, d, d, 270, 90);
        chemin.AddArc(zone.Right - d, zone.Bottom - d, d, d, 0, 90);
        chemin.AddArc(zone.X, zone.Bottom - d, d, d, 90, 90);
        chemin.CloseFigure();
        return chemin;
    }

    /// <summary>Pastille d’état : fond doux, point coloré, texte en gras.</summary>
    public static void DessinerPastille(Graphics g, Rectangle cellule, string texte, Color couleur, Color fond,
        bool pointille = false, bool aDroite = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var taille = TextRenderer.MeasureText(g, texte, PolicePetiteGras, Size.Empty, TextFormatFlags.NoPadding);
        var largeur = taille.Width + Px(26);
        var hauteur = Px(22);
        var x = aDroite ? cellule.Right - Px(10) - largeur : cellule.X + Px(10);
        var zone = new Rectangle(x, cellule.Y + (cellule.Height - hauteur) / 2, largeur, hauteur);
        using var chemin = Arrondi(zone, hauteur / 2f);
        if (pointille)
        {
            using var trait = new Pen(BordureForte) { DashStyle = DashStyle.Dash };
            g.DrawPath(trait, chemin);
        }
        else
        {
            using var pinceau = new SolidBrush(fond);
            g.FillPath(pinceau, chemin);
        }
        using (var point = new SolidBrush(couleur))
            g.FillEllipse(point, zone.X + Px(9), zone.Y + (hauteur - Px(6)) / 2f, Px(6), Px(6));
        TextRenderer.DrawText(g, texte, PolicePetiteGras, new Point(zone.X + Px(19), zone.Y + (hauteur - taille.Height) / 2),
            couleur, TextFormatFlags.NoPadding);
    }

    /// <summary>Cellule « personne » : avatar à initiales, nom en gras, rôle en dessous.</summary>
    public static void DessinerPersonne(Graphics g, Rectangle cellule, string nom, string? detail, Color texte)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var d = Px(32);
        var avatar = new Rectangle(cellule.X + Px(12), cellule.Y + (cellule.Height - d) / 2, d, d);
        using (var fond = new SolidBrush(GrisDoux)) g.FillEllipse(fond, avatar);
        TextRenderer.DrawText(g, Initiales(nom), PolicePetiteGras, avatar, Color.FromArgb(57, 65, 74),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var x = avatar.Right + Px(11);
        var largeur = Math.Max(0, cellule.Right - x - Px(6));
        var hNom = TextRenderer.MeasureText(g, "Ag", PoliceGras).Height;
        if (string.IsNullOrEmpty(detail))
        {
            TextRenderer.DrawText(g, nom, PoliceGras, new Rectangle(x, cellule.Y, largeur, cellule.Height), texte,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            return;
        }
        var hDetail = TextRenderer.MeasureText(g, "Ag", PolicePetite).Height;
        var y = cellule.Y + (cellule.Height - hNom - hDetail + Px(2)) / 2;
        TextRenderer.DrawText(g, nom, PoliceGras, new Rectangle(x, y, largeur, hNom), texte,
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, detail, PolicePetite, new Rectangle(x, y + hNom - Px(2), largeur, hDetail), Secondaire,
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    /// <summary>Bouton dessiné dans une cellule (Entrée, Sortie, Corriger…).</summary>
    public static Rectangle DessinerBoutonCellule(Graphics g, Rectangle cellule, string texte, Style style, bool actif = true)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var police = style is Style.Entree or Style.Sortie ? PoliceGras : Police;
        var mesure = TextRenderer.MeasureText(g, texte, police);
        var largeur = Math.Max(mesure.Width + Px(18), style is Style.Entree or Style.Sortie ? Px(104) : 0);
        var hauteur = Px(32);
        var zone = new Rectangle(cellule.Right - Px(12) - largeur, cellule.Y + (cellule.Height - hauteur) / 2, largeur, hauteur);
        var (fond, bord, encre) = Couleurs(style);
        if (!actif) (fond, bord, encre) = (Color.FromArgb(246, 247, 248), Bordure, Discret);
        using var chemin = Arrondi(new RectangleF(zone.X + .5f, zone.Y + .5f, zone.Width - 1, zone.Height - 1), Px(6));
        using (var pinceau = new SolidBrush(fond)) g.FillPath(pinceau, chemin);
        using (var trait = new Pen(bord)) g.DrawPath(trait, chemin);
        TextRenderer.DrawText(g, texte, police, zone, encre,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        return zone;
    }

    public static (Color Fond, Color Bord, Color Encre) Couleurs(Style style) => style switch
    {
        Style.Principal => (Accent, Accent, Color.White),
        Style.Entree => (Vert, Vert, Color.White),
        Style.Sortie => (Color.White, Rouge, Rouge),
        Style.Danger => (Color.White, Rouge, Rouge),
        _ => (Color.White, BordureForte, Texte)
    };
}

/// <summary>Bouton plat aux coins arrondis, dans les couleurs du thème.</summary>
internal sealed class Bouton : Button
{
    private readonly Interface.Style style;
    private bool survol;
    private string? icone;
    private int? largeur;
    public string? Icone { get => icone; set { icone = value; Size = GetPreferredSize(Size.Empty); } }
    /// <summary>Largeur imposée (en pixels à 96 ppp), sinon la largeur suit le texte.</summary>
    public int? Largeur { get => largeur; set { largeur = value; Size = GetPreferredSize(Size.Empty); } }

    public Bouton(Interface.Style style)
    {
        this.style = style;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = style is Interface.Style.Entree or Interface.Style.Sortie ? Interface.PoliceGras : Interface.Police;
        Height = Interface.Px(34);
        UseVisualStyleBackColor = false;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (largeur is int fixe) return new Size(Interface.Px(fixe), Interface.Px(36));
        var texte = TextRenderer.MeasureText(Text, Font);
        var place = icone is null ? 0 : Interface.Px(24);
        return new Size(Math.Max(Interface.Px(84), texte.Width + place + Interface.Px(26)), Interface.Px(34));
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Size = GetPreferredSize(Size.Empty); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Size = GetPreferredSize(Size.Empty); }
    protected override void OnMouseEnter(EventArgs e) { survol = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { survol = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Interface.FondDe(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var (fond, bord, encre) = Interface.Couleurs(style);
        if (survol && Enabled)
            fond = style switch
            {
                Interface.Style.Principal => Interface.AccentSurvol,
                Interface.Style.Entree => Color.FromArgb(22, 110, 65),
                Interface.Style.Sortie or Interface.Style.Danger => Interface.RougeDoux,
                _ => Interface.Survol
            };
        if (!Enabled) (fond, bord, encre) = (Color.FromArgb(246, 247, 248), Interface.Bordure, Interface.Discret);
        using var chemin = Interface.Arrondi(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), Interface.Px(6));
        using (var pinceau = new SolidBrush(fond)) g.FillPath(pinceau, chemin);
        using (var trait = new Pen(bord)) g.DrawPath(trait, chemin);
        var texte = TextRenderer.MeasureText(g, Text, Font);
        var place = icone is null ? 0 : Interface.Px(24);
        var x = (Width - texte.Width - place) / 2;
        if (icone is not null)
            TextRenderer.DrawText(g, icone, Interface.Icones, new Rectangle(x, 0, Interface.Px(20), Height), encre,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x + place, 0, texte.Width, Height), encre,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues)
        {
            using var focus = new Pen(Interface.Accent, 2);
            using var cadre = Interface.Arrondi(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), Interface.Px(6));
            g.DrawPath(focus, cadre);
        }
    }
}

/// <summary>Puce de filtre (Tous, Présents…) : pressée en noir, sinon contour gris.</summary>
internal sealed class Puce : Control
{
    private bool presse;
    public bool Presse { get => presse; set { presse = value; AccessibleDescription = value ? "sélectionné" : null; Invalidate(); } }

    public Puce(string texte)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable, true);
        Text = texte;
        Font = Interface.Police;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = texte;
        TabStop = true;
        Size = new Size(TextRenderer.MeasureText(texte, Font).Width + Interface.Px(24), Interface.Px(30));
        Margin = new Padding(0, 0, Interface.Px(6), 0);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Interface.FondDe(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var chemin = Interface.Arrondi(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), (Height - 1) / 2f);
        using (var fond = new SolidBrush(presse ? Interface.Texte : Color.White)) g.FillPath(fond, chemin);
        using (var bord = new Pen(Focused ? Interface.Accent : presse ? Interface.Texte : Interface.BordureForte, Focused ? 2 : 1))
            g.DrawPath(bord, chemin);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, presse ? Color.White : Color.FromArgb(59, 67, 77),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Carte blanche aux coins arrondis, avec une fine bordure.</summary>
internal class Carte : Panel
{
    public Carte()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Interface.Surface;
        Padding = new Padding(1);
        Margin = Padding.Empty;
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
        using var bord = new Pen(Interface.Bordure);
        e.Graphics.DrawPath(bord, chemin);
    }
}

/// <summary>Bandeau de section en haut d’une carte, avec un trait en dessous.</summary>
internal sealed class BandeauCarte : Panel
{
    public BandeauCarte()
    {
        Dock = DockStyle.Top;
        BackColor = Interface.Surface;
        Padding = new Padding(Interface.Px(12), Interface.Px(9), Interface.Px(12), Interface.Px(9));
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var trait = new Pen(Interface.Bordure);
        e.Graphics.DrawLine(trait, 0, Height - 1, Width, Height - 1);
    }
}

/// <summary>Grille sans rectangle de focus pointillé.</summary>
internal sealed class GrilleDouce : DataGridView
{
    public GrilleDouce() => DoubleBuffered = true;

    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.Handled || e.RowIndex < 0) return;
        e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.Focus);
        e.Handled = true;
    }
}
