using System.Globalization;
using Atinox.Commun;

namespace Atinox.Bureau;

internal sealed class FormulaireComptes : Form
{
    private readonly TextBox admin;
    private readonly TextBox secretaire;
    public CreationComptes Saisie => new(admin.Text, secretaire.Text);

    public FormulaireComptes()
    {
        Interface.Fenetre(this, "Atinox · Premiers accès", new Size(530, 455));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        var panneau = Interface.Colonne(24);
        Controls.Add(panneau);
        panneau.Controls.Add(Interface.Titre("Créer les deux comptes", 18));
        panneau.Controls.Add(Interface.TexteSecondaire("Choisis deux mots de passe distincts, de 12 caractères ou plus."));
        admin = Interface.Champ(panneau, "Mot de passe administrateur", secret: true, limite: 128);
        var confirmerAdmin = Interface.Champ(panneau, "Confirmer le mot de passe administrateur", secret: true, limite: 128);
        secretaire = Interface.Champ(panneau, "Mot de passe secrétaire", secret: true, limite: 128);
        var confirmerSecretaire = Interface.Champ(panneau, "Confirmer le mot de passe secrétaire", secret: true, limite: 128);
        var bouton = Interface.Bouton("Créer les comptes");
        panneau.Controls.Add(bouton);
        AcceptButton = bouton;
        bouton.Click += (_, _) =>
        {
            if (admin.Text.Length < 12 || secretaire.Text.Length < 12 ||
                admin.Text == secretaire.Text || admin.Text != confirmerAdmin.Text || secretaire.Text != confirmerSecretaire.Text)
            {
                Interface.Alerte(this, new InvalidOperationException(
                    "Choisis deux mots de passe distincts d’au moins 12 caractères et vérifie leurs confirmations."));
                return;
            }
            DialogResult = DialogResult.OK;
        };
    }
}

internal sealed class FormulaireSaisie : Form
{
    private readonly FlowLayoutPanel panneau;
    private readonly Label erreur = Interface.TexteSecondaire("");
    private bool ecriture;

    private FormulaireSaisie(string titre, int hauteur)
    {
        Interface.Fenetre(this, "Atinox · " + titre, new Size(550, hauteur));
        MinimumSize = new Size(530, hauteur);
        panneau = Interface.Colonne(24);
        Controls.Add(panneau);
        panneau.Controls.Add(Interface.Titre(titre, 18));
        erreur.ForeColor = Interface.Rouge;
        erreur.MaximumSize = new Size(460, 0);
        FormClosing += (_, e) => e.Cancel = ecriture;
    }

    public static FormulaireSaisie Employe(Employe? employe, Func<FicheEmploye, Task> sauvegarder)
    {
        var form = new FormulaireSaisie(employe is null ? "Ajouter un employé" : "Modifier la fiche employé", 425);
        var champs = form.panneau;
        var nom = Interface.Champ(champs, "Nom complet", employe?.Nom ?? "", limite: 120);
        var tel = Interface.Champ(champs, "Numéro de téléphone", employe?.Telephone ?? "", limite: 40);
        var role = Interface.Champ(champs, "Rôle", employe?.Role ?? "", limite: 100);
        var taux = Interface.Champ(champs, "Taux horaire en DH",
            employe?.TauxCentimes is int valeur ? (valeur / 100m).ToString("F2") : "", limite: 12);
        form.BasDePage(async () =>
        {
            var saisie = taux.Text.Trim().Replace(',', '.');
            if (!decimal.TryParse(saisie, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var montant)
                || montant is < 0 or > 10_000 || montant * 100 != decimal.Truncate(montant * 100))
                throw new InvalidOperationException("Indique un taux entre 0 et 10 000 DH avec deux décimales au maximum.");
            await sauvegarder(new FicheEmploye(nom.Text, role.Text, tel.Text, (int)(montant * 100)));
        });
        return form;
    }

    public static FormulaireSaisie Corriger(PointageDetail detail, Func<Correction, Task> sauvegarder)
    {
        var form = new FormulaireSaisie("Corriger le pointage", 515);
        var champs = form.panneau;
        var entree = Date(champs, "Entrée", detail.Pointage.Entree);
        var sortie = Date(champs, "Sortie", detail.Pointage.Sortie ?? detail.Pointage.Entree);
        sortie.ShowCheckBox = true;
        sortie.Checked = detail.Pointage.Sortie.HasValue;
        var motif = Interface.Champ(champs, "Motif de la correction", largeur: 450, limite: 300);
        if (detail.Historique.Length > 0)
        {
            champs.Controls.Add(Interface.TexteSecondaire("Historique des corrections"));
            var historique = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Size = new Size(470, 115), AccessibleName = "Historique des corrections" };
            historique.Lines = detail.Historique.SelectMany(c => new[]
            {
                $"{Interface.Horodatage(c.Date)}  {c.Motif}",
                $"Avant  {Interface.Horodatage(c.AncienneEntree)} → {Interface.Horodatage(c.AncienneSortie)}",
                $"Après  {Interface.Horodatage(c.NouvelleEntree)} → {Interface.Horodatage(c.NouvelleSortie)}",
                ""
            }).ToArray();
            champs.Controls.Add(historique);
        }
        form.BasDePage(() => sauvegarder(new Correction(
            entree.Value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            sortie.Checked ? sortie.Value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : null,
            motif.Text, detail.Version)));
        return form;
    }

    private static DateTimePicker Date(FlowLayoutPanel panneau, string titre, DateTimeOffset valeur)
    {
        panneau.Controls.Add(Interface.TexteSecondaire(titre));
        var date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm:ss",
            Width = 340, Value = valeur.DateTime, AccessibleName = titre, Margin = new Padding(0, 0, 0, 8) };
        panneau.Controls.Add(date);
        return date;
    }

    private void BasDePage(Func<Task> valider)
    {
        panneau.Controls.Add(erreur);
        var ligne = Interface.Ligne();
        ligne.Margin = new Padding(0, 12, 0, 0);
        var enregistrer = Interface.Bouton("Enregistrer");
        var annuler = Interface.Bouton("Annuler", Interface.Marine);
        annuler.DialogResult = DialogResult.Cancel;
        ligne.Controls.Add(enregistrer);
        ligne.Controls.Add(annuler);
        panneau.Controls.Add(ligne);
        AcceptButton = enregistrer;
        CancelButton = annuler;
        enregistrer.Click += async (_, _) =>
        {
            if (ecriture) return;
            enregistrer.Enabled = annuler.Enabled = false;
            erreur.Text = "";
            ecriture = true;
            try
            {
                await valider();
                ecriture = false;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception probleme) { erreur.Text = probleme.Message; }
            finally
            {
                ecriture = false;
                enregistrer.Enabled = annuler.Enabled = true;
            }
        };
    }
}
