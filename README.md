# Atinox · Pointage et paie

Atinox est une application de bureau pour deux PC Windows 64 bits. Le PC de la secrétaire héberge le service et la base de données. Le poste administrateur consulte la même base via le Wi-Fi privé du bureau. Le service utilise l’horloge et le fuseau horaire du PC hôte.

## Installer au bureau

1. Décompresse l’archive sur les deux PC. Sur celui de la secrétaire, lance **Installer-Atinox.cmd**, choisis **1** et accepte la demande Windows d’élévation. Un raccourci Atinox est ajouté au bureau.
2. Ouvre Atinox sur ce PC, clique sur **Créer les comptes** et choisis deux mots de passe distincts. Connecte-toi en tant qu’administrateur. Dans **Réglages**, enregistre l’heure et la durée réelles de la pause, puis relève l’adresse du PC hôte et le code de connexion. Le réglage initial est une pause à 12 h 00 de 60 minutes.
3. Sur ton PC, lance le même installateur, choisis **2**, puis ouvre Atinox. Saisis l’adresse du PC hôte et son code de connexion. Choisis **Administrateur** et connecte-toi. Ajoute l’équipe dans **Employés**. Sur le poste hôte, ouvre ensuite la session **Secrétaire**.
4. Vérifie avec un pointage d’essai sur les deux PC. Utilise le réseau privé du bureau, avec communication autorisée entre les deux PC. Si l’adresse du PC hôte change, relève la nouvelle dans **Réglages**. Une adresse réservée par le routeur évite d’avoir à la ressaisir.

Le paquet est fourni sans signature d’éditeur. Si Windows bloque le script parce que l’archive vient d’Internet, vérifie que le ZIP est bien celui reçu pour Atinox, puis utilise **Propriétés → Débloquer** sur ce ZIP avant de l’extraire à nouveau.

L’administrateur peut actualiser les pointages à la demande. Les vues de pointage, d’équipe et de paie se rafraîchissent aussi toutes les 30 secondes lorsqu’elles sont ouvertes. Le pointage continue sur le PC hôte si le Wi-Fi est coupé. Tant que l’hôte est éteint ou en veille, le poste administrateur ne peut pas charger de nouvelles données. Le service démarre avec Windows, indépendamment de la fenêtre Atinox.

## Utilisation

- **Secrétaire** · sélectionne un employé, clique sur le bouton vert **Marquer l’entrée** ou le bouton rouge **Marquer la sortie**, puis confirme. L’heure du pointage est celle du PC hôte au moment de la confirmation.
- **Administrateur** · ajoute les fiches employés et leurs taux horaires. Dans **Paie mensuelle**, sélectionne un mois et un employé pour consulter le détail par jour en DH. Un pointage ouvert reste signalé et est exclu de la somme du mois. Tu peux le compléter, ou corriger un pointage fermé, dans **Voir ou corriger le pointage**. La correction demande un motif et conserve les heures précédentes dans l’historique.
- **Pause** · seules les secondes travaillées pendant la plage configurée sont déduites. Un employé qui part avant la pause ne perd aucune minute. Les nouvelles entrées prennent le taux horaire et la pause en vigueur à l’entrée. Les heures supplémentaires utilisent ce même taux. La paie répartit les pointages qui traversent minuit entre les dates correspondantes et arrondit le total mensuel de chaque employé au centime.

Les échanges sur le réseau sont chiffrés. Le code de connexion sert à vérifier l’identité du PC hôte et le mot de passe donne accès au compte. Pour préserver la séparation des droits, utilise un compte Windows standard pour la secrétaire et réserve les mots de passe et les droits Windows administrateur aux personnes autorisées. Vérifie l’heure et le fuseau du PC hôte lors de l’installation.

## Données et sauvegarde

Sur le PC hôte, les données sont dans `C:\ProgramData\Atinox\Donnees`. Le service utilise un compte Windows de service distinct et l’installation limite l’accès à ce dossier. Pour faire une copie cohérente de sauvegarde, un administrateur Windows peut arrêter **Atinox Pointage** dans l’application Services, copier le dossier **Donnees** vers un emplacement protégé, puis redémarrer le service. La copie contient les pointages, les comptes et l’identité du PC hôte. À la réinstallation sur les mêmes postes, l’installateur conserve ce dossier.

## Compiler

Depuis ce dossier, avec le SDK .NET 8 et un accès à NuGet, lance `bash Installation/construire-windows.sh` sur macOS ou Linux. L’archive générée se trouve dans `dist`.
