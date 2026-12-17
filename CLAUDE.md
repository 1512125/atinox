# Atinox · Pointage et paie — règles du projet

Lis ce fichier au début de chaque session. `HANDOFF.md` décrit l'état initial (rédigé par une autre IA) : vérifie toujours ses affirmations dans le code avant de t'y fier.

## Décisions validées par le propriétaire

- **Modèle de pointage : la secrétaire pointe pour les employés.** Les employés n'ont pas de compte et ne se connectent pas. Ne pas ajouter de connexion employé, de PIN ou de QR code sans demande explicite.
- Deux comptes seulement : `admin` et `secretaire`.
- Le pointage se fait uniquement depuis le PC hôte (connexion locale) et utilise **l'heure du serveur**. Jamais d'heure saisie par la secrétaire.
- La secrétaire ne peut ni modifier ni supprimer un pointage. Seul l'admin corrige, avec un **motif obligatoire**, et les heures d'origine sont conservées dans `corrections`.
- Pas de double entrée ouverte (index unique `un_pointage_en_cours`) ni de chevauchement.
- Mots de passe hachés (PBKDF2-SHA256, 600 000 itérations, sel aléatoire). Ne jamais stocker ni journaliser un mot de passe en clair.
- **Pas de biométrie** (empreinte, visage) : données sensibles, loi marocaine 09-08 / CNDP.
- Heures supplémentaires au même taux que les heures normales. Montants en centimes de DH (entiers), arrondis une fois par employé et par mois.
- **Retirer un employé** (bouton « Retirer de l’équipe » dans la fenêtre « Modifier », pas sur la ligne) : s’il a au moins un pointage, sa fiche est archivée (« Anciens employés », réintégrable) et ses heures restent dans la paie ; sinon elle peut être supprimée définitivement. Impossible de retirer un employé qui a un pointage ouvert.
- **Style validé** : la référence visuelle est `Apercu/Atinox-Nouveau-Style.html` (sobre, proche de Windows 11, une seule couleur d'accent bleu acier, couleurs réservées aux états, navigation latérale, un bouton Entrée/Sortie par ligne). Pas de dégradés ni d'émojis.
- **Fonctions validées à ajouter** : recherche et filtres, compteurs du jour, alerte des sorties oubliées, export CSV de la paie (`;`, UTF-8 avec BOM), journal des corrections, total équipe dans la paie.
- Fonctionnement hors Internet : deux PC Windows sur le Wi-Fi privé du bureau, base SQLite sur le PC de la secrétaire.

## Architecture

- `Commun/` : contrats partagés (records).
- `Serveur/` : ASP.NET Core Kestrel, HTTPS sur le port 47931, SQLite (`Base.cs`), heures et pause (`Temps.cs`), routes et droits (`Program.cs`).
- `Bureau/` : client WinForms .NET 8 (Windows seulement, ne s'exécute pas sur Mac).
- `Installation/` : installateur Windows et `construire-windows.sh` (génère `dist/Atinox-Windows-x64.zip`).
- `Tests/` : tests xUnit du serveur (`dotnet test Tests/Tests.csproj`, à lancer avant chaque commit qui touche le serveur).
- `Apercu/` : maquette HTML avec données fictives, indépendante du logiciel.

## Façon de travailler

- Petites étapes : **une fonctionnalité, un test, un commit**.
- Tout contrôle de droits se fait côté serveur, jamais seulement dans l'interface.
- Textes de l'interface et messages d'erreur en français.
- Aucune donnée réelle d'employé dans le dépôt : seulement des données de démonstration fictives.
- Aucun mot de passe, clé ou certificat dans le dépôt (`identite.pfx`, `*.sqlite3` restent hors Git).
- Après une modification du serveur ou du client, reconstruire l'archive avec `bash Installation/construire-windows.sh`.
