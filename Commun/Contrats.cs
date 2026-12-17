namespace Atinox.Commun;

public record Initialisation(bool Configure);
public record CreationComptes(string Admin, string Secretaire);
public record Identifiants(string Compte, string MotDePasse);
public record Session(string Jeton, string Compte);
public record Pause(string Debut, int Minutes);
public record Employe(int Id, string Nom, string Role, string? Telephone, int? TauxCentimes,
    bool Archive = false, int Pointages = 0);
public record FicheEmploye(string Nom, string Role, string Telephone, int TauxCentimes);
public record Pointage(int Id, int EmployeId, DateTimeOffset Entree, DateTimeOffset? Sortie,
    int TauxCentimes, string DebutPause, int MinutesPause, bool Corrige);
public record LignePointage(int EmployeId, int? PointageId, DateTimeOffset? Entree,
    DateTimeOffset? Sortie, int SecondesPayees, bool EnPause);
public record Tableau(DateTimeOffset Heure, Employe[] Employes, LignePointage[] Pointages);
public record Correction(string Entree, string? Sortie, string Motif, string Version);
public record Historique(DateTimeOffset Date, DateTimeOffset AncienneEntree, DateTimeOffset? AncienneSortie,
    DateTimeOffset NouvelleEntree, DateTimeOffset? NouvelleSortie, string Motif);
public record PointageDetail(Pointage Pointage, string Version, Historique[] Historique);
public record LigneMensuelle(int PointageId, int EmployeId, DateOnly Date, DateTimeOffset Entree,
    DateTimeOffset? Sortie, int SecondesPause, int SecondesPayees, int TauxCentimes, bool Corrige);
public record TotalMensuel(int EmployeId, int SecondesPayees, long MontantCentimes, int Incomplets);
public record Rapport(Employe[] Employes, LigneMensuelle[] Lignes, TotalMensuel[] Totaux);
public record Erreur(string Message);
public record ConnexionBureau(string[] Adresses, string Code);
public record Retrait(bool Supprime);
public record LigneJournal(int PointageId, int EmployeId, string Nom, DateTimeOffset Date,
    DateTimeOffset AncienneEntree, DateTimeOffset? AncienneSortie,
    DateTimeOffset NouvelleEntree, DateTimeOffset? NouvelleSortie, string Motif);
