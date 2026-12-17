using System.Globalization;

namespace Atinox.Bureau;

internal static class Interface
{
    public static readonly Color Marine = Color.FromArgb(20, 37, 55);
    public static readonly Color Bleu = Color.FromArgb(31, 81, 173);
    public static readonly Color Fond = Color.FromArgb(243, 246, 250);
    public static readonly Color Texte = Color.FromArgb(24, 37, 53);
    public static readonly Color Secondaire = Color.FromArgb(77, 94, 115);
    public static readonly Color Vert = Color.FromArgb(24, 111, 64);
    public static readonly Color Rouge = Color.FromArgb(173, 41, 49);

    public static void Fenetre(Form form, string titre, Size taille)
    {
        form.Text = titre;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ClientSize = taille;
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.BackColor = Fond;
        form.ForeColor = Texte;
        form.Font = new Font("Segoe UI", 10);
    }

    public static Label Titre(string texte, int taille = 22) => new()
    {
        Text = texte, AutoSize = true, Font = new Font("Segoe UI", taille, FontStyle.Bold), ForeColor = Marine,
        Margin = new Padding(0, 0, 0, 12)
    };

    public static Label TexteSecondaire(string texte) => new()
    {
        Text = texte, AutoSize = true, ForeColor = Secondaire, Margin = new Padding(0, 6, 0, 6)
    };

    public static Button Bouton(string texte, Color? couleur = null) => new()
    {
        Text = texte, AutoSize = true, MinimumSize = new Size(110, 38), Padding = new Padding(12, 0, 12, 0),
        BackColor = couleur ?? Bleu, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
        Margin = new Padding(0, 0, 8, 4), Cursor = Cursors.Hand, UseVisualStyleBackColor = false
    };

    public static FlowLayoutPanel Colonne(int marge = 20) => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        Padding = new Padding(marge), AutoScroll = true, BackColor = Color.White
    };

    public static FlowLayoutPanel Ligne() => new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };

    public static TextBox Champ(FlowLayoutPanel panneau, string libelle, string valeur = "",
        int largeur = 340, bool secret = false, int limite = 120)
    {
        panneau.Controls.Add(TexteSecondaire(libelle));
        var champ = new TextBox { Text = valeur, Width = largeur, UseSystemPasswordChar = secret,
            MaxLength = limite, AccessibleName = libelle, Margin = new Padding(0, 0, 0, 8) };
        panneau.Controls.Add(champ);
        return champ;
    }

    public static DataGridView Grille(params (string Nom, int Poids)[] colonnes)
    {
        var grille = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, AllowUserToResizeRows = false, MultiSelect = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = Color.FromArgb(224, 232, 241), EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 37, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
        };
        grille.RowTemplate.Height = 40;
        grille.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(231, 237, 245);
        grille.ColumnHeadersDefaultCellStyle.ForeColor = Marine;
        grille.DefaultCellStyle.ForeColor = Texte;
        grille.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 228, 247);
        grille.DefaultCellStyle.SelectionForeColor = Marine;
        grille.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 253);
        foreach (var (nom, poids) in colonnes)
            grille.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = nom, FillWeight = poids,
                SortMode = DataGridViewColumnSortMode.NotSortable, MinimumWidth = 64 });
        return grille;
    }

    public static void Remplir(DataGridView grille, IEnumerable<(int Id, object?[] Valeurs)> lignes)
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
                if (Equals(id, selection) && choix is null) choix = ligne;
            }
            if (choix is not null) grille.CurrentCell = choix.Cells[0];
            else if (selection is not null) grille.ClearSelection();
            if (haut > 0 && haut < grille.Rows.Count) grille.FirstDisplayedScrollingRowIndex = haut;
        }
        finally { grille.ResumeLayout(); }
    }

    public static string Duree(int secondes)
    {
        var duree = TimeSpan.FromSeconds(secondes);
        return $"{(long)duree.TotalHours:00} h {duree.Minutes:00} min {duree.Seconds:00} s";
    }

    public static string Dirhams(long centimes) => $"{centimes / 100m:N2} DH";

    public static string Horodatage(DateTimeOffset? instant) =>
        instant?.ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture) ?? "—";

    public static void Alerte(IWin32Window fenetre, Exception erreur) =>
        MessageBox.Show(fenetre, erreur.Message, "Atinox", MessageBoxButtons.OK, MessageBoxIcon.Information);
}
