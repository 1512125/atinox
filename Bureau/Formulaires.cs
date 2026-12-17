using System.Globalization;
using Atinox.Commun;

namespace Atinox.Bureau;

/// <summary>Fenêtre de dialogue au style de l’application : titre, contenu, pied avec les boutons.</summary>
internal class FenetreDialogue : Form
{
    protected readonly FlowLayoutPanel Contenu;
    protected readonly FlowLayoutPanel Actions;
    protected readonly FlowLayoutPanel Gauche;
    protected readonly Label Erreur;
    private readonly TableLayoutPanel racine;

    protected FenetreDialogue(string titre, string? sousTitre = null, int largeur = 460)
    {
        Interface.Fenetre(this, "Atinox · " + titre, new Size(largeur, 200));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Interface.Surface;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        racine = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
            Padding = new Padding(Interface.Px(24), Interface.Px(20), Interface.Px(24), Interface.Px(18)),
            Margin = Padding.Empty, BackColor = Interface.Surface, MinimumSize = new Size(Interface.Px(largeur), 0) };
        racine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(racine);
        var entete = Interface.Titre(titre);
        entete.Font = new Font("Segoe UI Semibold", 13f);
        racine.Controls.Add(entete);
        if (sousTitre is not null)
            racine.Controls.Add(Interface.TexteSecondaire(sousTitre, largeur - 50));
        Contenu = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, Interface.Px(4), 0, 0), Padding = Padding.Empty };
        racine.Controls.Add(Contenu);
        Erreur = Interface.TexteSecondaire("", largeur - 50);
        Erreur.ForeColor = Interface.Rouge;
        Erreur.Margin = new Padding(0, Interface.Px(8), 0, 0);
        racine.Controls.Add(Erreur);
        var pied = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill,
            Margin = new Padding(0, Interface.Px(18), 0, 0), Padding = Padding.Empty };
        pied.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pied.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Gauche = Interface.Ligne();
        Actions = Interface.Ligne();
        pied.Controls.Add(Gauche, 0, 0);
        pied.Controls.Add(Actions, 1, 0);
        racine.Controls.Add(pied);
    }

    protected Button AjouterBouton(string texte, Interface.Style style, DialogResult? resultat = null)
    {
        var bouton = Interface.Bouton(texte, style);
        bouton.Margin = new Padding(Interface.Px(8), 0, 0, 0);
        if (resultat.HasValue) bouton.DialogResult = resultat.Value;
        Actions.Controls.Add(bouton);
        return bouton;
    }
}

internal sealed class Dialogue : FenetreDialogue
{
    private Dialogue(string titre, string message, string? confirmer, Interface.Style style) : base(titre)
    {
        var texte = Interface.TexteSecondaire(message, 410);
        texte.ForeColor = Interface.Texte;
        Contenu.Controls.Add(texte);
        if (confirmer is null)
        {
            AcceptButton = CancelButton = AjouterBouton("OK", Interface.Style.Principal, DialogResult.OK);
            return;
        }
        CancelButton = AjouterBouton("Annuler", Interface.Style.Secondaire, DialogResult.Cancel);
        AcceptButton = AjouterBouton(confirmer, style, DialogResult.OK);
        ActiveControl = (Control)CancelButton;
    }

    public static void Information(IWin32Window? parent, string titre, string message)
    {
        using var d = new Dialogue(titre, message, null, Interface.Style.Principal);
        d.ShowDialog(parent);
    }

    public static bool Confirmer(IWin32Window parent, string titre, string message, string bouton,
        Interface.Style style = Interface.Style.Principal)
    {
        using var d = new Dialogue(titre, message, bouton, style);
        return d.ShowDialog(parent) == DialogResult.OK;
    }
}

internal sealed class FormulaireComptes : FenetreDialogue
{
    private readonly TextBox admin;
    private readonly TextBox secretaire;
    public CreationComptes Saisie => new(admin.Text, secretaire.Text);

    public FormulaireComptes() : base("Créer les deux comptes",
        "Choisis deux mots de passe différents, de 12 caractères ou plus. Garde-les en lieu sûr.")
    {
        StartPosition = FormStartPosition.CenterScreen;
        admin = Interface.Champ(Contenu, "Mot de passe administrateur", secret: true, limite: 128, largeur: 410);
        var confirmerAdmin = Interface.Champ(Contenu, "Confirmer le mot de passe administrateur", secret: true, limite: 128, largeur: 410);
        secretaire = Interface.Champ(Contenu, "Mot de passe secrétaire", secret: true, limite: 128, largeur: 410);
        var confirmerSecretaire = Interface.Champ(Contenu, "Confirmer le mot de passe secrétaire", secret: true, limite: 128, largeur: 410);
        CancelButton = AjouterBouton("Annuler", Interface.Style.Secondaire, DialogResult.Cancel);
        var bouton = AjouterBouton("Créer les comptes", Interface.Style.Principal);
        AcceptButton = bouton;
        bouton.Click += (_, _) =>
        {
            if (admin.Text.Length < 12 || secretaire.Text.Length < 12 ||
                admin.Text == secretaire.Text || admin.Text != confirmerAdmin.Text || secretaire.Text != confirmerSecretaire.Text)
            {
                Erreur.Text = "Choisis deux mots de passe différents d’au moins 12 caractères et vérifie leurs confirmations.";
                return;
            }
            DialogResult = DialogResult.OK;
        };
    }
}

internal sealed class FormulaireSaisie : FenetreDialogue
{
    /// <summary>Résultat renvoyé quand l’administrateur demande « Retirer de l’équipe ».</summary>
    public const DialogResult Retirer = DialogResult.Abort;
    private bool ecriture;

    private FormulaireSaisie(string titre, string? sousTitre = null, int largeur = 460) : base(titre, sousTitre, largeur)
    {
        FormClosing += (_, e) => e.Cancel = ecriture;
    }

    public static FormulaireSaisie Employe(Employe? employe, Func<FicheEmploye, Task> sauvegarder)
    {
        var form = new FormulaireSaisie(employe is null ? "Ajouter un employé" : "Modifier la fiche",
            employe is null ? "Le taux horaire est enregistré sur chaque entrée." : null);
        var champs = form.Contenu;
        var nom = Interface.Champ(champs, "Nom complet", employe?.Nom ?? "", limite: 120, largeur: 410);
        var role = Interface.Champ(champs, "Rôle", employe?.Role ?? "", limite: 100, largeur: 410);
        var ligne = Interface.Ligne();
        ligne.Margin = Padding.Empty;
        var colTel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false,
            Margin = new Padding(0, 0, Interface.Px(14), 0) };
        var colTaux = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false,
            Margin = Padding.Empty };
        var tel = Interface.Champ(colTel, "Téléphone", employe?.Telephone ?? "", limite: 40, largeur: 198);
        var taux = Interface.Champ(colTaux, "Taux horaire (DH)",
            employe?.TauxCentimes is int valeur ? (valeur / 100m).ToString("0.00", Interface.Francais) : "", limite: 12, largeur: 198);
        ligne.Controls.AddRange([colTel, colTaux]);
        champs.Controls.Add(ligne);
        if (employe is not null)
        {
            var retirer = Interface.Bouton("Retirer de l’équipe", Interface.Style.Danger);
            retirer.Margin = Padding.Empty;
            retirer.Click += (_, _) => { form.DialogResult = Retirer; form.Close(); };
            form.Gauche.Controls.Add(retirer);
        }
        form.Valider(employe is null ? "Ajouter" : "Enregistrer", async () =>
        {
            var saisie = taux.Text.Trim().Replace(',', '.').Replace(" ", "");
            if (!decimal.TryParse(saisie, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var montant)
                || montant is < 0 or > 10_000 || montant * 100 != decimal.Truncate(montant * 100))
                throw new InvalidOperationException("Indique un taux entre 0 et 10 000 DH avec deux décimales au maximum.");
            await sauvegarder(new FicheEmploye(nom.Text, role.Text, tel.Text, (int)(montant * 100)));
        });
        return form;
    }

    public static FormulaireSaisie Corriger(PointageDetail detail, string nom, Func<Correction, Task> sauvegarder)
    {
        var form = new FormulaireSaisie("Corriger le pointage",
            nom + " · les heures d’origine restent dans le journal des corrections.", 500);
        var champs = form.Contenu;
        var entree = Date(champs, "Entrée", detail.Pointage.Entree);
        var sortie = Date(champs, "Sortie", detail.Pointage.Sortie ?? detail.Pointage.Entree);
        sortie.ShowCheckBox = true;
        sortie.Checked = detail.Pointage.Sortie.HasValue;
        champs.Controls.Add(Interface.TexteSecondaire("Décoche la sortie pour laisser le pointage ouvert.", 450));
        var motif = Interface.Champ(champs, "Motif (obligatoire)", largeur: 450, limite: 300);
        motif.PlaceholderText = "Ex. : oubli de pointage signalé par l’employé";
        if (detail.Historique.Length > 0)
        {
            champs.Controls.Add(Interface.Etiquette("Corrections précédentes"));
            var historique = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Size = new Size(Interface.Px(450), Interface.Px(110)), AccessibleName = "Corrections précédentes",
                BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(246, 247, 249) };
            historique.Lines = detail.Historique.SelectMany(c => new[]
            {
                $"{Interface.Horodatage(c.Date)} · {c.Motif}",
                $"   Avant : {Interface.Horodatage(c.AncienneEntree)} → {Interface.Horodatage(c.AncienneSortie)}",
                $"   Après : {Interface.Horodatage(c.NouvelleEntree)} → {Interface.Horodatage(c.NouvelleSortie)}",
                ""
            }).ToArray();
            champs.Controls.Add(historique);
        }
        form.Valider("Enregistrer la correction", () =>
        {
            if (string.IsNullOrWhiteSpace(motif.Text))
                throw new InvalidOperationException("Indique le motif de la correction.");
            if (sortie.Checked && sortie.Value <= entree.Value)
                throw new InvalidOperationException("La sortie doit être après l’entrée.");
            return sauvegarder(new Correction(
                entree.Value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                sortie.Checked ? sortie.Value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : null,
                motif.Text, detail.Version));
        });
        form.ActiveControl = motif;
        return form;
    }

    private static DateTimePicker Date(Control panneau, string titre, DateTimeOffset valeur)
    {
        panneau.Controls.Add(Interface.Etiquette(titre));
        var date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dddd dd/MM/yyyy   HH:mm",
            Width = Interface.Px(300), Value = valeur.DateTime, AccessibleName = titre, Margin = new Padding(0, 0, 0, Interface.Px(2)) };
        panneau.Controls.Add(date);
        return date;
    }

    private void Valider(string texte, Func<Task> valider)
    {
        var annuler = AjouterBouton("Annuler", Interface.Style.Secondaire, DialogResult.Cancel);
        var enregistrer = AjouterBouton(texte, Interface.Style.Principal);
        AcceptButton = enregistrer;
        CancelButton = annuler;
        enregistrer.Click += async (_, _) =>
        {
            if (ecriture) return;
            enregistrer.Enabled = annuler.Enabled = false;
            Erreur.Text = "";
            ecriture = true;
            try
            {
                await valider();
                ecriture = false;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception probleme) { Erreur.Text = probleme.Message; }
            finally
            {
                ecriture = false;
                if (!IsDisposed) enregistrer.Enabled = annuler.Enabled = true;
            }
        };
    }
}
