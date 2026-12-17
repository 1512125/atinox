# Passation à Claude · Atinox Pointage & Paie

État au 17 décembre 2026. Une première version a été développée et compilée. La prochaine étape est de la valider sur deux postes Windows. Reprends le projet existant en conservant les décisions ci-dessous.

## Projet et livrables

- Dossier local sur le Mac du propriétaire · `/Users/mohamed/Documents/ChatGPT/mohamed/Atinox`.
- Les chemins ci-dessous sont relatifs à ce dossier. Si tu es dans Claude Code, ouvre le dossier Atinox. Si tu reçois cette passation comme pièce jointe et as besoin d’éditer le projet, demande aussi le dossier des sources.
- [Guide d’installation et de sauvegarde](README.md).
- [Archive Windows x64](dist/Atinox-Windows-x64.zip), environ 104 Mio. Elle contient les deux exécutables autonomes, le lanceur d’installation, le script PowerShell et le guide.
- [Aperçu interactif sur Mac](Apercu/Atinox-Apercu.html) et images [Pointage](Apercu/Pointage.png) et [Paie](Apercu/Paie.png). L’aperçu est une reconstitution HTML avec des données fictives. Il fonctionne indépendamment du logiciel et de sa base.
- Au moment de cette passation, les sources Atinox sont locales et non suivies par Git. Le dossier `dist/` est ignoré. Une copie du dossier est nécessaire pour les transférer vers un autre environnement.

## Fonctionnement validé par le propriétaire

- **Installation de bureau Windows sur deux PC.** Chacun ouvre Atinox depuis son bureau. Les postes utilisent le Wi-Fi privé du bureau et une base commune sur le PC de la secrétaire. Le fonctionnement courant ne dépend ni d’un navigateur ni d’Internet.
- **Secrétaire.** Elle sélectionne un employé, utilise le bouton vert **Marquer l’entrée** ou le bouton rouge **Marquer la sortie**, puis confirme. Le service enregistre automatiquement l’heure du PC hôte. Le compte secrétaire ne peut ni saisir d’heure manuellement, ni modifier, ni supprimer de pointage.
- **Administrateur.** Il consulte les données depuis son PC. Les vues de pointage, d’équipe et de paie se rafraîchissent toutes les 30 secondes lorsqu’elles sont ouvertes. Le bouton **Actualiser** permet une consultation à la demande. Seul ce compte peut corriger un pointage. Toute correction exige un motif et conserve les heures d’origine.
- **Employés.** Nom complet, téléphone, rôle en texte libre et taux horaire individuel en DH.
- **Pause.** L’admin règle l’heure de début et la durée dans **Réglages**, par exemple 60 ou 90 minutes. Le compteur déduit uniquement le temps qui chevauche la pause, puis reprend automatiquement après. Le réglage initial est 12 h 00 pour 60 minutes et doit être adapté au bureau.
- **Paie.** Total et détail journalier par employé et par mois. Les heures supplémentaires ont le même taux que les heures normales. Chaque entrée conserve le taux et la pause en vigueur à ce moment. Les pointages ouverts sont signalés et exclus du montant. Une période traversant un changement de mois est répartie entre les deux mois. Le total est arrondi au centime par employé et par mois.
- **Panne de Wi-Fi.** Le pointage continue sur le PC hôte via la connexion locale. Le poste admin reprend la consultation quand le réseau revient, si le PC hôte est allumé et éveillé.

## Architecture et points d’entrée

| Élément | Sources et rôle |
| --- | --- |
| Application native | [Bureau/](Bureau/), C# et WinForms sur .NET 8. `FenetreConnexion.cs` gère la connexion et l’installation initiale des comptes. `FenetreBureau.cs` contient les écrans. `Client.cs` gère HTTPS et la vérification du certificat de l’hôte. |
| Service hôte | [Serveur/](Serveur/), ASP.NET Core Kestrel sur HTTPS/TCP 47931. `Program.cs` définit les routes et contrôle les droits. Les opérations de pointage et la création initiale des comptes exigent une connexion locale au PC hôte. |
| Stockage et calcul | `Serveur/Base.cs` gère SQLite, le pointage, l’historique, les réglages et les totaux. `Serveur/Temps.cs` gère les heures et les plages de pause selon le fuseau du PC hôte. |
| Contrats partagés | [Commun/Contrats.cs](Commun/Contrats.cs), objets échangés par le service et l’application. |
| Installation | [Installation/](Installation/). `Installer-Atinox.cmd` propose le rôle hôte ou administrateur. `Installation.ps1` installe le service `AtinoxPointage` sur l’hôte, protège le dossier de données, crée les raccourcis et ouvre le port au sous-réseau local sur les profils Windows Privé/Domaine. |
| Données sur l’hôte | `C:\ProgramData\Atinox\Donnees\pointages.sqlite3`. L’identité HTTPS privée est dans le même dossier. Le certificat public `C:\ProgramData\Atinox\hote.cer` permet le jumelage local. Le poste admin utilise l’adresse et le code du certificat affichés dans **Réglages** sur l’hôte. |

Sur macOS ou Linux, reconstruire l’archive depuis Atinox avec le SDK .NET 8, Python 3, `zip` et un accès à NuGet.

```bash
bash Installation/construire-windows.sh
```

Si le SDK est installé ailleurs, la variable `ATINOX_DOTNET` accepte le chemin de l’exécutable `dotnet`. La sortie est `dist/Atinox-Windows-x64.zip`.

## Vérifications réalisées

- Le service .NET a été exécuté sur Mac avec une base de test. Vérifications réussies pour l’accès local et via l’adresse réseau, la séparation des droits, le refus d’une double entrée simultanée, la correction historisée et la conservation de la base après redémarrage.
- Calculs vérifiés pour une journée entière, une demi-journée, un chevauchement partiel avec la pause, un changement de taux, un passage à minuit entre deux mois et un pointage ouvert.
- Le client .NET a accepté le code correspondant au certificat HTTPS et refusé un code incorrect. La partie WinForms a été compilée pour Windows x64. L’intégrité de l’archive et des deux exécutables a été vérifiée.
- L’aperçu HTML a été testé dans Chrome sur Mac pour la sélection, la confirmation d’une sortie, la paie et les réglages de pause.

## Ce qui reste à vérifier

1. Faire une installation réelle sur deux PC Windows x64 avec l’archive actuelle. Le lancement du service Windows, les autorisations des dossiers, le pare-feu, les raccourcis et l’affichage WinForms ont été préparés et restent à tester sur Windows. Le paquet est fourni sans signature d’éditeur.
2. Sur le PC hôte, créer les deux comptes puis relever l’adresse et le code dans **Réglages**. Connecter l’autre poste et vérifier la lecture en mode admin.
3. Avec des employés fictifs, vérifier les boutons et leur confirmation, l’arrivée d’un nouveau pointage sur le PC admin, une correction historisée et le calcul en DH après réglage de la pause.
4. Couper le Wi-Fi du PC hôte pour confirmer que la secrétaire peut encore pointer, puis le reconnecter et vérifier que l’admin peut récupérer les nouveaux pointages. Les tests sur Mac ont vérifié le fonctionnement local isolé. Ce scénario physique reste à valider sur les deux postes.
5. Si le pilote révèle un problème, corriger la cause dans les sources, reconstruire l’archive puis rejouer le scénario. Mettre les données réelles en service après la validation du pilote.

Le périmètre actuel couvre le pointage et le calcul des montants à partir des heures enregistrées. La discussion Atinox sur le catalogue, le calcul de matériaux et la modélisation 3D concernait un autre logiciel.
