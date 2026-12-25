---
lang: fr
pagetitle: Aide de Disk Activity Monitor
---

# Guide d'aide de Disk Activity Monitor {#disk-activity-monitor-help-guide}

Ce guide couvre l'installation, l'utilisation courante, les alertes, les diagnostics de l'état des disques, la recherche du TBW nominal, l'interface en ligne de commande, la maintenance, le dépannage et la compilation des versions.

Dans le tableau de bord de la zone de notification, sélectionnez le bouton **?** en haut pour ouvrir ce guide dans une fenêtre modale. La compilation convertit cette source Markdown en un fichier `HELP.html` mis en forme et navigable ; les liens externes s'ouvrent dans le navigateur par défaut, et `Esc` ferme la fenêtre modale.

Pour les détails d'architecture et les informations destinées aux contributeurs, consultez [README.md](README.md). Pour les remarques propres au programme d'installation, consultez [installer/README.md](installer/README.md).

## Sommaire {#contents}

- [Ce que mesure Disk Activity Monitor](#what-disk-activity-monitor-measures)
- [Installer et démarrer](#install-and-start)
- [Visite du tableau de bord](#dashboard-tour)
- [Endurance du SSD et durée de vie consommée](#ssd-endurance-and-drive-life-used)
- [Recherche du TBW nominal](#rated-tbw-lookup)
- [Alertes, masquage et mise en sourdine](#alerts-dismissal-and-snoozing)
- [Analyse SMART en direct](#live-smart-scan)
- [Principales demandes d'écriture des applications](#top-application-write-requests)
- [Règles de suspension automatique](#auto-suspend-rules)
- [Langue](#language)
- [Référence des paramètres](#settings-reference)
- [Guide de la ligne de commande](#command-line-guide)
- [Fichiers, confidentialité et sauvegarde](#files-privacy-and-backup)
- [Dépannage](#troubleshooting)
- [Désinstallation et réinitialisation](#uninstall-and-reset)
- [Flux de travail de développement et de publication](#developer-and-release-workflows)

---

## Ce que mesure Disk Activity Monitor {#what-disk-activity-monitor-measures}

Disk Activity Monitor combine plusieurs sources de données Windows :

- Les **compteurs de performances des disques physiques** fournissent le trafic réel en lecture et en écriture qui atteint chaque disque.
- Les **événements FileIO ETW du noyau** attribuent aux processus les demandes d'E/S logiques sur les fichiers.
- Les **données de stockage et WMI de Windows** identifient les disques, le type de support, les correspondances de volumes, l'état de santé et les informations de fiabilité.
- La **télémétrie SMART/NVMe** fournit, lorsqu'elle est prise en charge, les écritures cumulées, l'usure, la température, la capacité de réserve, les erreurs de support, les arrêts non sécurisés et d'autres champs associés.
- L'**événement Disk 11 du journal Système de Windows** révèle les erreurs récurrentes sur le chemin du contrôleur, qui peuvent signaler une instabilité du câble, du port, de l'alimentation, du boîtier ou du contrôleur.

Deux valeurs d'apparence semblable ont des significations différentes :

1. Les **écritures par disque** correspondent au trafic du périphérique physique et constituent la donnée de référence pour le suivi de l'endurance des SSD.
2. Les **écritures par processus** sont les demandes d'écriture logiques de fichiers émises par les logiciels. La mise en cache, le regroupement des écritures, les données écrasées et l'activité sur plusieurs disques peuvent faire différer ces totaux des écritures physiques sur disque.

Le collecteur agrège les échantillons dans des compartiments SQLite d'une minute. Le tableau de bord regroupe ensuite ces compartiments en vues horaires, quotidiennes et hebdomadaires.

### Unités {#units}

Toutes les tailles de données et tous les débits de transfert utilisent les unités décimales du SI, la même convention que les capacités des disques et les TBW nominaux des fabricants : 1 KB = 1 000 octets, 1 MB = 1 000 000 octets, 1 GB = 10^9 octets et 1 TB = 10^12 octets. Les écritures cumulées peuvent donc être comparées directement à un TBW nominal. Les paramètres de taille, comme les seuils des alertes d'écriture, le seuil de bruit des processus, le seuil par fichier, l'avertissement de taille de la base de données et la taille maximale du programme d'installation, utilisent les mêmes unités. Les seules exceptions sont les deux limites de mémoire du suivi en direct, exprimées en KiB (1 KiB = 1 024 octets).

Les versions antérieures à 1.4.18 affichaient des quantités binaires avec des unités décimales : les mêmes écritures cumulées paraissaient donc environ 9 % plus faibles en TB, et un seuil de `10` GB correspondait en réalité à 10,74 GB décimaux. Les valeurs de seuil des paramètres existants sont conservées telles que vous les avez saisies et correspondent désormais à la quantité décimale affichée.

---

## Installer et démarrer {#install-and-start}

### Recommandé : programme d'installation autonome {#recommended-self-contained-installer}

Téléchargez le programme d'installation adapté depuis la [dernière version publiée sur GitHub](https://github.com/andrewtheart/DiskActivityMonitor/releases/latest) :

- `DiskActivityMonitor-Setup-<version>-x64.exe` pour les PC Windows 64 bits courants.
- `DiskActivityMonitor-Setup-<version>-x86.exe` pour Windows 32 bits.

Le programme d'installation est autonome : l'ordinateur cible n'a pas besoin d'un runtime .NET installé séparément. Il installe :

- Le service Windows `DiskActivityMonitor`, qui s'exécute en tant que LocalSystem et démarre automatiquement.
- Le tableau de bord de la zone de notification.
- L'intégration au menu Démarrer et, en option, le lancement à l'ouverture de session.

### Réinstallation ou mise à niveau {#reinstalling-or-upgrading}

Le programme d'installation ferme l'application de la zone de notification en cours d'exécution, arrête le service existant et annule son inscription, attend que Windows ait réellement supprimé cette inscription, remplace les fichiers, puis inscrit de nouveau le service. Si l'installation est interrompue après l'annulation de l'inscription du service, le programme d'installation rétablit l'inscription à partir du binaire du service encore présent sur le disque.

Si des données précédentes sont présentes, deux questions vous sont posées. Chacune propose les deux mêmes boutons : **Supprimer les données existantes** à gauche et **Conserver les données existantes** à droite, la conservation étant sélectionnée par défaut.

1. **Paramètres** : conservez vos seuils, préférences et identifiants d'API existants, ou repartez des valeurs par défaut.
2. **Base de données** : conservez votre historique de surveillance ou démarrez avec une nouvelle base de données vide. La boîte de dialogue indique le chemin de la base de données, sa taille, la date de début de la collecte et la date de sa dernière mise à jour. Si vous choisissez de supprimer, le fichier `diskactivity.db` existant et ses fichiers journaux `-wal`/`-shm` sont renommés en `diskactivity-replaced-<timestamp>.db` dans le même dossier : rien n'est réellement effacé, et vous pouvez supprimer ou réexaminer cette archive vous-même.

Les deux questions sont ignorées lorsque le programme d'installation est exécuté avec `/SUPPRESSMSGBOXES` ; les valeurs par défaut (conserver les paramètres, conserver la base de données) s'appliquent alors.

### Lancement en mode développement {#development-launch}

À partir de la racine du dépôt :

```powershell
.\run.ps1
```

Pour forcer d'abord une compilation :

```powershell
.\run.ps1 -Build
```

Ou démarrez séparément les processus de développement du service et de la zone de notification :

```powershell
.\scripts\run-dev.ps1
```

L'exécution du collecteur sans élévation de privilèges est prise en charge pour le développement, mais l'attribution des processus par ETW et certaines données SMART et de fiabilité peuvent alors être indisponibles. Le collecteur se rabat dans ce cas sur les compteurs d'E/S des processus Win32, de portée plus large.

### Installation du service par script {#scripted-service-installation}

Depuis une invite PowerShell avec élévation de privilèges, à la racine du dépôt :

```powershell
.\scripts\install.ps1
```

Ce script publie des fichiers intermédiaires dans le répertoire `publish` du dépôt, copie les fichiers exécutables dans le répertoire `%ProgramFiles%\Disk Activity Monitor Dev` protégé par des ACL, recrée le service à partir de ce chemin protégé, le démarre, ajoute un raccourci de démarrage et ouvre le tableau de bord.

---

## Visite du tableau de bord {#dashboard-tour}

### En-tête {#header}

- **Sélecteur de disque :** permet de choisir un disque physique ou **Tous les disques**. Les disques que le collecteur voit actuellement sont listés en premier, avec les SSD en tête. À la première ouverture, le tableau de bord sélectionne le SSD qui contient Windows, s'il en existe un. En mode Tous les disques, les valeurs de synthèse, de tendance et de débit sont additionnées ; le graphique en direct conserve des séries de lecture et d'écriture distinctes pour chaque disque. L'usure SMART, le pourcentage du TBW et le temps avant le TBW nominal restent propres à chaque disque, car ces valeurs d'état ne peuvent pas être combinées de façon fiable.
- **Disques remplacés ou débranchés :** l'historique, les totaux cumulés ainsi que les paramètres de TBW et d'alerte propres à chaque disque sont associés au disque physique, reconnu grâce à l'identifiant que Windows indique pour lui, et non à son numéro de disque Windows, qui peut changer après une reconnexion ou un redémarrage. Un disque qui n'est plus connecté conserve son historique et apparaît comme **non connecté** ; un autre disque qui reçoit son ancien numéro démarre avec son propre historique et ses propres paramètres.
- **Actualiser :** relit immédiatement les données actuelles.
- **Paramètres :** bascule entre le tableau de bord et la configuration modifiable.

### Cartes de synthèse {#summary-cards}

Les cartes affichent :

- Les écritures du jour.
- Les écritures des dernières 24 heures.
- Les écritures des sept derniers jours.
- Le temps estimé avant d'atteindre le TBW nominal configuré au rythme d'écriture récent.

### Panneau d'endurance du SSD {#ssd-endurance-panel}

Ce panneau affiche :

- Le TBW nominal ou la plage de valeurs configurée.
- La durée de vie consommée.
- Les octets écrits et lus cumulés, lorsque le disque les expose.
- Le temps avant le TBW nominal.
- La moyenne récente des écritures par heure, par jour et par semaine.

### Graphique de tendance {#trend-chart}

La courbe **Total écrit au fil du temps** peut afficher :

- **1 h :** la dernière heure.
- **24 h :** le dernier jour.
- **7 j :** la dernière semaine.
- **30 j :** le dernier mois.
- **Personnalisé :** des dates de début et de fin que vous choisissez. La date de fin est incluse ; si vous choisissez la date du jour, la plage se termine à l'heure actuelle.

La carte indique l'augmentation absolue sur la plage ainsi qu'un rythme moyen par heure, par jour ou par semaine. Le graphique choisit automatiquement des points à l'échelle de la minute, de l'heure ou du jour pour que les longues plages restent lisibles. Pointez le graphique et faites défiler avec la molette de la souris ou le pavé tactile pour passer à des fenêtres de temps plus courtes ou plus longues. Le graphique d'activité en direct prend en charge le même geste dans sa fenêtre de conservation configurée. Survolez un sommet de la courbe pour afficher son horodatage local exact et sa valeur numérique. Les barres et les segments des graphiques en anneau offrent la même info-bulle avec la valeur exacte.

Lorsque le disque indique ses octets écrits cumulés via SMART/NVMe, l'extrémité actuelle de la courbe est ancrée sur cette valeur fournie par le disque. Les valeurs antérieures sont reconstituées en soustrayant les écritures physiques enregistrées par le collecteur. Si les écritures cumulées ne sont pas disponibles, la courbe représente le total cumulé des écritures physiques enregistrées depuis le début de la surveillance. Une période pendant laquelle le service ou l'ordinateur était arrêté est inconnue : le graphique n'invente pas d'écritures et ne les répartit pas sur cette interruption.

### Débit {#throughput}

La carte de débit affiche le débit moyen, le débit médian et celui de la minute la plus chargée, en MB/s, sur 1 heure, 24 heures, 7 jours ou 30 jours.

La moyenne et la médiane n'utilisent que les minutes pendant lesquelles le collecteur surveillait réellement et a lu les compteurs de chaque disque sélectionné. Une minute surveillée sans activité disque compte pour zéro ; une minute manquée parce que le service ou l'ordinateur était arrêté, ou parce que les compteurs d'un disque sélectionné n'ont pas pu être lus, n'est pas prise en compte. La carte affiche la couverture de surveillance de la période sélectionnée. Lorsque la couverture atteint le seuil de couverture élevée configuré, elle affiche également une moyenne en temps calendaire. En dessous de ce seuil, la moyenne calendaire n'est pas affichée, plutôt que de considérer le temps manquant comme une période d'inactivité.

### Apparence des graphiques et panneaux réductibles {#chart-appearance-and-collapsible-panels}

Cliquez avec le bouton droit sur un graphique du tableau de bord et choisissez **Configurer le graphique** pour modifier les couleurs de ses séries visibles. Le graphique en direct propose une couleur de lecture et une couleur d'écriture pour chaque disque sélectionné ; les mesures agrégées ont leur propre couleur. Saisissez une couleur hexadécimale à six chiffres ou utilisez le sélecteur de couleurs de Windows. Ces personnalisations sont enregistrées pour l'utilisateur Windows actuel.

Chaque carte de premier niveau du tableau de bord et des paramètres comporte un petit chevron en haut à droite. Une carte réduite garde son titre visible, et son état est mémorisé pour l'utilisateur Windows actuel.

### Processus et Centre d'alertes {#processes-and-alert-center}

- **Principales demandes d'écriture des applications** classe les écritures logiques des processus pour la plage de temps sélectionnée.
- **Centre d'alertes** affiche les alertes non masquées de la dernière heure.
- La zone de recherche des alertes (**Filtrer les alertes par mot-clé**) filtre les lignes visibles du Centre d'alertes selon leur titre ou leur message ; la recherche ne tient pas compte de la casse.
- **Toutes les alertes** ouvre l'historique complet des alertes conservées, y compris les enregistrements masqués.

### Comportement de la zone de notification {#tray-behavior}

La fermeture du tableau de bord le masque simplement ; la collecte continue. Utilisez l'icône de la zone de notification pour le rouvrir. Le menu de la zone de notification comprend :

- Ouvrir le tableau de bord.
- Ouvrir le dossier de données.
- Quitter.

Quitter l'application de la zone de notification n'arrête pas le service Windows.

### Disques surveillés {#monitored-drives}

**Paramètres -> Disques surveillés** répertorie tous les disques enregistrés. Seuls les disques cochés sont surveillés. Tant que vous n'avez pas fait de choix, c'est le type du disque qui décide :

- Les SSD, disques Optane compris, sont surveillés.
- Les disques durs, les disques virtuels et les disques dont le support est inconnu ne sont pas surveillés. Un disque virtuel est fourni par un logiciel : c'est un disque RAM ou un VHD monté. Le support de beaucoup de disques USB est inconnu ; si l'un d'eux est un SSD, cochez-le vous-même.
- Le disque depuis lequel Windows s'exécute est surveillé, quel que soit son type.

Déterminer le type ne lit ni n'écrit aucune donnée sur le disque. Les lecteurs de disquettes et les lecteurs optiques ne sont pas répertoriés, car Windows ne tient pas de compteurs de disque physique pour eux.

Enregistrez pour appliquer une modification. Tant qu'un disque n'est pas surveillé :

- Le collecteur n'enregistre ni ses lectures ni ses écritures et ne lit pas ses données SMART, et ce disque ne déclenche aucune alerte, erreurs de contrôleur comprises. Pour les données SMART, une modification prend effet à la prochaine analyse des disques, dans les cinq minutes.
- Les fichiers situés sur ses lettres de lecteur ne comptent ni dans les totaux par processus ni dans l'historique par fichier. Cela nécessite ETW : les compteurs Win32 de secours ne savent pas sur quel disque écrit un processus.
- **Tous les disques** et l'info-bulle de la zone de notification ne couvrent que les disques surveillés. Sélectionnez le disque lui-même pour voir l'historique déjà enregistré ; rien n'est supprimé.
- Le temps passé hors surveillance compte comme non surveillé, et non comme inactif : son débit d'écriture reste donc exact lorsque vous le surveillez de nouveau.

Windows est toujours interrogé sur les disques présents ; le disque reste donc dans les listes. **Lancer une analyse SMART en direct** depuis l'une de ses alertes antérieures le lit malgré tout.

---

## Endurance du SSD et durée de vie consommée {#ssd-endurance-and-drive-life-used}

### TBW nominal {#rated-tbw}

TBW signifie **terabytes written** (téraoctets écrits) : il s'agit de la valeur d'endurance en écriture annoncée par le fabricant. Configurez une valeur pour chaque SSD chaque fois que possible. Lorsque la valeur est inconnue, le tableau de bord utilise une **estimation prudente de 150 à 600 TBW**, signalée comme telle.

Une valeur peut être :

- Une valeur unique, comme `600 TBW`.
- Une plage définie par une borne inférieure et une borne supérieure, lorsque le modèle ou la capacité exacts sont incertains.

Les Paramètres proposent un choix explicite entre **Valeur unique** et **Plage de valeurs**. Le mode plage exige un maximum supérieur au minimum. Dans le tableau de bord, les plages sont toujours affichées de la valeur basse à la valeur haute, par exemple `Drive Life Used: 3% to 10%`.

### Précision de la durée de vie consommée {#drive-life-used-precision}

Lorsque la télémétrie des écritures cumulées et un TBW nominal sont tous deux disponibles, la durée de vie consommée est calculée ainsi :

$$
\text{Durée de vie consommée} = \frac{\text{Octets écrits cumulés}}{\text{TBW nominal en octets}} \times 100
$$

Le tableau de bord affiche jusqu'à deux décimales. Par exemple, il peut afficher `~10.38%`.

De nombreux disques n'exposent leur champ d'usure SMART natif que sous forme de nombre entier. Lorsque le TBW nominal de ce disque est configuré, le calcul précis écritures cumulées/TBW constitue la valeur principale, et la valeur SMART en pourcentage entier est affichée à titre complémentaire. Lorsque la valeur n'est que la plage par défaut supposée, c'est l'usure SMART propre au disque qui devient la valeur principale, et la part de la plage supposée est affichée à titre complémentaire, car une valeur générique ne constitue pas une preuve concernant ce disque. Si les écritures cumulées ne sont pas disponibles, le tableau de bord utilise la valeur d'usure SMART du disque en pourcentage entier ; si l'usure SMART n'est pas disponible, il compare les écritures cumulées à la valeur en vigueur, quelle qu'elle soit.

### Limites des projections {#projection-caveats}

Le nombre d'années estimé avant le TBW utilise la moyenne récente par temps surveillé et n'est affiché que lorsque la couverture de surveillance récente atteint le seuil de couverture élevée configuré. Cela évite qu'un long arrêt du service ne fasse paraître la durée de vie du disque artificiellement longue. Il ne s'agit ni d'une prédiction de panne ni d'un calcul de garantie. Un changement de charge de travail peut modifier sensiblement la projection.

La couverture d'un disque ne compte que les minutes pendant lesquelles ses propres compteurs de performances ont été lus. Si Windows cesse de renvoyer des mesures pour un disque alors que le collecteur continue de fonctionner, ces minutes sont considérées comme manquantes pour ce disque, et non comme inactives : elles réduisent sa couverture, et son rythme d'écriture est calculé à partir des minutes où il a été mesuré. Un disque connecté mais inactif conserve une couverture complète, car ses compteurs renvoient des mesures nulles valides. Un disque déconnecté n'est pas censé être lu ; son absence ne réduit donc pas la couverture. Lorsqu'un disque n'est pas mesuré pendant deux minutes consécutives, le service consigne un avertissement qui indique le disque et l'erreur de compteur, puis un autre avertissement lorsque ses mesures reprennent.

Une fois que l'historique couvre la **Fenêtre de couverture d'endurance** configurée, la couverture récente est une valeur glissante sur ce nombre de jours (7 par défaut, configurable de 1 à 365). Chaque nouvelle minute surveillée retire aussi la minute située exactement une fenêtre de couverture plus tôt. La couverture peut donc rester inchangée pendant la surveillance lorsqu'une minute surveillée en remplace une autre ; elle augmente lorsqu'une ancienne minute manquante sort de la fenêtre. Le tableau de bord affiche à la fois le pourcentage et le nombre de minutes surveillées par rapport au nombre de minutes demandées, afin que ce comportement soit visible.

### Alertes d'endurance {#endurance-alerts}

Le profil par défaut s'applique à tous les SSD et comporte trois conditions activables indépendamment :

- **Le temps estimé avant la limite d'endurance** passe sous **1 an**.
- **L'endurance restante indiquée par SMART** descend à **20 % ou moins**. Cette condition utilise uniquement la valeur d'usure SMART/NVMe propre au disque.
- **Les écritures cumulées atteignent 80 % du TBW nominal** (plage acceptée : 1-1000 %). Avec une plage de valeurs configurée, le pourcentage est mesuré par rapport à la borne inférieure. Les paramètres enregistrés par une version antérieure à 1.4.18, à l'époque où la condition de pourcentage restant couvrait aussi la consommation du TBW, héritent de ce choix : la condition n'est activée que si la condition de pourcentage restant l'était, au seuil de `100 - remaining%` (par exemple, 5 % restants deviennent 95 % du TBW).

Chaque condition utilise les preuves les plus spécifiques disponibles :

| Condition | Source, par ordre de préférence |
|---|---|
| Endurance restante indiquée par SMART | L'usure SMART du disque uniquement. Les disques qui n'indiquent pas d'usure ne la déclenchent jamais. |
| Écritures cumulées par rapport au TBW | Le TBW nominal configuré pour ce disque. La plage par défaut supposée n'est utilisée que si le disque n'indique aucune usure SMART. |
| Temps estimé avant la limite d'endurance | Le TBW nominal configuré pour ce disque ; à défaut, 100 % d'usure SMART, extrapolé à partir du rythme d'usure du disque ; sinon, la plage par défaut supposée. |

Les disques NVMe continuent de comptabiliser l'usure au-delà de 100 % une fois leur endurance nominale dépassée (jusqu'à 255 %), et ces valeurs sont conservées : un disque qui indique une usure de 115 % a 0 % d'endurance restante.

L'extrapolation SMART divise les écritures cumulées par l'usure indiquée. Comme les disques indiquent des pourcentages entiers, la projection est affichée sous forme de plage entre `w%` et `w+1%` d'usure, et c'est l'extrémité la plus courte qui est comparée au seuil.

Chaque notification indique la mesure qui l'a déclenchée, précise si le TBW nominal est configuré ou supposé, et inclut l'usure SMART du disque lorsqu'elle est indiquée, placée juste après le premier motif pour qu'elle reste visible lorsque Windows raccourcit une notification longue. Seule l'usure SMART, c'est-à-dire la mesure que le disque fait lui-même de son usure, conduit à conseiller de prévoir un remplacement. Un TBW nominal configuré est un budget d'écriture plutôt qu'un point de fin de vie : les notifications fondées sur le TBW conseillent donc plutôt de sauvegarder vos données et de surveiller l'état SMART. Lorsque la seule preuve est un TBW nominal supposé, la notification suggère de définir le TBW nominal du disque (ou d'utiliser **Rechercher le TBW nominal**).

Lorsque les écritures cumulées ont déjà dépassé un objectif de TBW, la notification et le tableau de bord l'indiquent (« Atteint », ou « Borne inférieure atteinte » pour une plage) au lieu de prédire un temps restant. Un dépassement est un fait établi : il est donc signalé avant même que la couverture de surveillance soit suffisante pour projeter un rythme d'écriture ; de même, lorsqu'aucun TBW nominal n'est configuré pour le disque, un disque dont l'usure SMART est déjà supérieure ou égale à 100 % déclenche la condition de temps estimé sans nécessiter de compteur d'écritures cumulées. Atteindre un TBW nominal ne signifie pas la fin de vie ; consultez l'usure SMART pour connaître la mesure propre au disque. Un disque entièrement surveillé qui n'a rien écrit récemment n'a aucun rythme d'écriture à projeter : le tableau de bord, la ligne de commande et les notifications l'indiquent plutôt que de demander davantage de couverture de surveillance. Si le TBW nominal effectif est 0 (par exemple si `defaultSsdTbw` est défini sur 0 sans valeur propre au disque), les pourcentages de TBW et le temps avant le TBW ne sont pas affichés, et seules les conditions fondées sur SMART peuvent se déclencher.

La valeur de temps accepte des **jours**, des **mois** ou des **ans**. Sélectionnez **Tous les disques** avant d'ouvrir les Paramètres pour modifier le profil par défaut. Sélectionnez un disque et activez **Remplacer les valeurs par défaut pour ce disque** pour définir des conditions différentes pour ce seul disque. La suppression du remplacement rétablit immédiatement le profil global pour ce disque.

Les projections fondées sur le TBW soustraient les écritures cumulées lorsque le disque les expose, et sinon les écritures observées depuis le début de la surveillance. Les écritures effectuées avant le début de la surveillance sont alors inconnues : le tableau de bord, la commande `dam endurance` et la notification signalent donc tous que la projection peut être optimiste. Les projections ne sont évaluées qu'avec une couverture de surveillance suffisante. Une condition franchie crée une ligne dans le Centre d'alertes et une notification Windows native. Les deux proposent les mêmes durées de mise en sourdine : 5 minutes, 30 minutes, 1 heure, 1 jour et 1 semaine. Cette mise en sourdine ne concerne que la règle d'endurance de ce disque ; les autres disques et les autres familles d'alertes continuent de fonctionner normalement.

---

## Recherche du TBW nominal {#rated-tbw-lookup}

### Configuration guidée {#guided-setup}

Si aucune clé Serper n'est configurée, l'application de la zone de notification propose au démarrage de configurer, si vous le souhaitez, la recherche en ligne :

- **Configurer :** ouvre l'étape de configuration de Serper.
- **Pas maintenant :** ferme la proposition ; elle réapparaît au prochain démarrage.
- **Ne plus afficher :** désactive la proposition au démarrage.

Vous pouvez rouvrir la configuration guidée depuis les Paramètres à tout moment.

### Choisir une méthode d'analyse {#choose-an-analysis-method}

Les Paramètres proposent deux choix distincts :

- **Vérification par Foundry Local :** utilise un modèle local (sur l'appareil) pour extraire des affirmations, puis valide chacune d'elles par rapport aux preuves sources.
- **Analyse des preuves Serper uniquement :** mode dégradé qui n'installe ni ne démarre jamais Foundry. Il n'accepte, de manière déterministe, que les valeurs TBW explicitement associées à la capacité du modèle demandé dans les titres et extraits Serper.

Les deux modes exigent une action explicite **Appliquer la valeur** ou **Appliquer la plage** avant de modifier la valeur du disque. Lorsque plusieurs valeurs étayées par des sources divergent, appliquer la plage complète préserve cette incertitude.

### Installer Foundry Local depuis l'application {#install-foundry-local-in-app}

Lorsque la fenêtre modale de recherche signale que Foundry Local est absent, sélectionnez **Installer Foundry Local**. L'application :

1. Utilise le Gestionnaire de package Windows pour installer le package officiel exact `Microsoft.FoundryLocal` depuis la source `winget`.
2. Vérifie l'installation avec `foundry --version`.
3. Recherche un modèle local compatible.
4. Propose le téléchargement séparé du modèle lorsqu'il est encore nécessaire, puis reprend la recherche.

L'installation ne commence qu'une fois que vous avez sélectionné le bouton. Les contrats du package et de la source sont acceptés pour cette installation demandée, et Windows peut demander votre approbation. Si `winget` n'est pas disponible, installez ou mettez à jour **Programme d'installation d'application** (App Installer) depuis le Microsoft Store, puis réessayez. Les prérequis Microsoft actuels de Foundry Local incluent Windows 11 version 24H2 ou ultérieure et un GPU compatible DirectX 12 ; sur les systèmes non pris en charge, l'erreur du gestionnaire de package s'affiche dans la fenêtre modale.

### Confidentialité et flux de données {#privacy-and-data-flow}

Une recherche avec Foundry se déroule en deux étapes :

1. **Recherche web Serper :** envoie le modèle du disque et les termes de recherche à Serper.
2. **Vérification par Foundry Local :** analyse localement, sur l'ordinateur, les preuves renvoyées.

L'application rejette les valeurs candidates qui ne sont pas explicitement étayées par le texte source ou qui ne correspondent pas à la capacité du disque demandé.

Le mode Serper uniquement effectue la même recherche web, mais remplace l'étape 2 par une analyse déterministe. Il est clairement signalé comme dégradé et ne prétend pas effectuer de vérification par IA locale.

### Stockage des clés API {#api-key-storage}

Les clés API Google et Serper sont stockées par utilisateur Windows dans :

`%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json`

Les clés sont chiffrées avec Windows DPAPI dans l'étendue `CurrentUser`. Une clé chiffrée pour un compte Windows ne peut pas être déchiffrée par un autre compte. Les anciens champs de clés en texte clair sont migrés vers des champs protégés lors de leur chargement.

Des variables d'environnement sont également prises en charge comme alternative :

- `SERPER_API_KEY`
- `GOOGLE_API_KEY`
- `GOOGLE_CSE_ID`

Serper est le fournisseur par défaut et recommandé pour les nouveaux utilisateurs. Google Custom Search reste disponible uniquement pour les clients existants qui bénéficient d'un droit acquis.

### Lancer une recherche {#run-a-lookup}

1. Sélectionnez le SSD.
2. Cliquez avec le bouton droit sur la pastille du TBW, marquée **(nominal)** ou **(estimation)**.
3. Choisissez **Rechercher le TBW nominal**.
4. Examinez les sources, leur concordance et les valeurs candidates.
5. Sélectionnez **Appliquer la valeur** pour une valeur unique, ou **Appliquer la plage** pour conserver des valeurs étayées mais contradictoires.

Rien ne change tant qu'un candidat n'a pas été explicitement appliqué.

---

## Alertes, masquage et mise en sourdine {#alerts-dismissal-and-snoozing}

### Types d'alertes {#alert-types}

Le collecteur peut déclencher des alertes pour :

- Des écritures élevées sur un SSD en une heure.
- Des écritures élevées ou critiques sur un SSD en 24 heures.
- Des écritures élevées d'un processus en une heure.
- Des écritures combinées élevées de l'ensemble des processus.
- L'endurance restante indiquée par SMART, des écritures cumulées atteignant une part donnée du TBW nominal, ou un temps estimé avant la limite d'endurance qui passe sous les seuils configurés.
- Des erreurs de contrôleur répétées (événement Disk 11 de Windows).

Un délai minimal entre deux alertes empêche la même règle de créer des alertes en continu pour la même portée.

### Centre d'alertes {#alert-center}

Le Centre d'alertes principal affiche une ligne regroupée par règle pour les occurrences non masquées de la dernière heure. Les répétitions sont résumées par un compteur.

### Masquer une alerte {#dismiss-an-alert}

Utilisez au choix :

- Le bouton **x** d'une ligne.
- Un clic droit, puis **Masquer dans le Centre d'alertes**.

Comme une ligne peut représenter plusieurs occurrences répétées, masquer la ligne masque toutes les occurrences qu'elle représente. Le masquage est conservé après un redémarrage.

Le masquage ne désactive **pas** la règle d'alerte. Une occurrence future peut de nouveau apparaître.

### Afficher ou restaurer les alertes masquées {#view-or-restore-dismissed-alerts}

1. Sélectionnez **Toutes les alertes** en haut à droite du Centre d'alertes.
2. Repérez un enregistrement marqué **Masquée**.
3. Sélectionnez **Restaurer** pour que cette occurrence puisse de nouveau figurer dans le Centre d'alertes principal (si elle se trouve encore dans la fenêtre d'une heure).

Les enregistrements masqués restent stockés jusqu'à ce que la purge normale liée à la durée de conservation les supprime.

### Mettre en sourdine ou masquer {#snooze-versus-dismiss}

- **Masquer** cache les occurrences d'alertes enregistrées.
- **Mettre un processus en sourdine** bloque les nouvelles alertes concernant un processus jusqu'à l'heure choisie. Les alertes par processus examinent les trois processus qui ont le plus écrit au cours de la dernière heure parmi ceux qui ne sont pas en sourdine : un processus en sourdine ne masque donc jamais un autre processus qui dépasse le seuil.
- **Mettre en sourdine l'avertissement d'endurance** bloque uniquement la règle d'endurance de ce disque jusqu'à l'heure choisie.
- **Tout mettre en sourdine** interrompt toute évaluation de nouvelles alertes jusqu'à l'heure choisie.

Masquez une alerte lorsque vous avez pris connaissance d'une notification. Utilisez la mise en sourdine lorsque vous prévoyez une charge de travail connue et que vous ne souhaitez temporairement plus recevoir de nouvelles alertes.

### Icône de la zone de notification {#tray-icon}

L'icône de la zone de notification reflète l'alerte non masquée la plus grave de la fenêtre récente d'une heure :

- Vert : aucune alerte d'avertissement ou critique visible.
- Orange : avertissement.
- Rouge : critique.

Le survol de l'icône indique la quantité écrite aujourd'hui sur un disque. Choisissez ce disque dans **Paramètres -> Alertes d'activité d'écriture -> Disque affiché dans l'info-bulle de l'icône de la zone de notification**. **Automatique** choisit le SSD qui contient Windows ; à défaut, le premier SSD connecté ; en l'absence de SSD, le disque qui contient Windows. Si le disque choisi n'est pas connecté, Automatique est utilisé jusqu'à son retour. Un disque qui n'indique ni numéro de série ni identifiant unique ne peut pas être reconnu après avoir été débranché : choisissez-le de nouveau après l'avoir reconnecté. Si la base de données de surveillance est réinitialisée et que le disque enregistré pour votre choix s'avère être un autre disque, l'info-bulle revient à Automatique.

L'étiquette SSD/HDD provient du type de support indiqué par Windows. Les disques plus anciens n'indiquent souvent aucun type de support ; le moniteur utilise alors la vitesse de rotation du disque, puis demande au disque s'il subit une pénalité de recherche (seuls les disques rotatifs en ont une). Faute de réponse, un disque que Windows décrit comme rotatif à une vitesse inconnue est considéré comme un HDD, et un disque NVMe comme un SSD. Dans les autres cas, le disque est affiché comme **support inconnu** au lieu d'être supposé être un SSD. Un disque fourni par un logiciel, comme un disque RAM ou un VHD monté, est affiché comme **disque virtuel**. Comme les disques durs, les disques virtuels et les disques dont le support est inconnu ne reçoivent aucune alerte de volume d'écriture SSD ni d'endurance, même si un paramètre d'alerte est enregistré pour eux.

---

## Analyse SMART en direct {#live-smart-scan}

Les alertes d'erreur de contrôleur proposent une action contextuelle nommée **Lancer une analyse SMART en direct**.

L'analyse est en lecture seule. Elle combine les preuves disponibles provenant des sources suivantes :

- `MSFT_PhysicalDisk` : état de santé, état opérationnel et détails opérationnels.
- `MSFT_StorageReliabilityCounter` : compteurs d'erreurs et température de fonctionnement maximale nominale du disque. Windows ne renvoie ces données qu'à un processus avec élévation de privilèges ; un tableau de bord sans élévation les ignore donc.
- `Win32_DiskDrive` : identité et état.
- La page de journal SMART/Health NVMe `0x02`, lue directement lorsqu'elle est disponible.
- Le nombre d'erreurs de contrôleur représenté par l'alerte.

Les valeurs indiquées par Windows et la télémétrie SMART directe sont affichées séparément, chacune accompagnée de sa source, afin que vous puissiez voir quand elles divergent ; un zéro mesuré par le disque est affiché comme zéro. Une valeur qu'aucune source n'a indiquée est affichée comme **Non indiqué** au lieu d'être considérée comme saine, et un disque qu'aucune source ne parvient à localiser est signalé comme indisponible. L'état de santé Windows est associé au disque par son numéro de disque local, et il est affiché comme **Non indiqué** si cette correspondance est ambiguë. Chaque requête Windows cesse d'attendre des résultats au bout de 10 secondes.

Un avertissement critique NVMe est décodé en ses différents indicateurs. Un avertissement qui signale uniquement une température hors du seuil du disque (trop chaude ou trop froide) est classé « attention », car le disque se rétablit dès que sa température revient dans sa plage nominale ; tout autre indicateur est classé « critique ». Les états opérationnels Windows tels que support défaillant, erreur d'E/S, erreur matérielle du périphérique et inutilisable sont classés « critique ».

Les niveaux de résultat possibles sont : sain, attention, critique, limité et indisponible.

### Limites des disques USB, RAID et virtuels {#usb-raid-and-virtual-disk-limitations}

De nombreux ponts USB, contrôleurs RAID, disques virtuels et certains pilotes de stockage ne transmettent pas les commandes SMART. **Limité** signifie que la télémétrie n'a pas pu être lue ; cela ne prouve pas que le disque ou la connexion sont en bon état.

En cas d'erreurs de contrôleur récurrentes :

1. Sauvegardez les données importantes.
2. Essayez un autre câble et un autre port.
3. Évitez les concentrateurs non alimentés.
4. Vérifiez l'alimentation et le refroidissement du boîtier.
5. Comparez le comportement avec une connexion SATA/NVMe directe lorsque c'est possible.
6. Examinez les événements Système de Windows pour repérer les récurrences.

---

## Principales demandes d'écriture des applications {#top-application-write-requests}

La table des processus indique quels logiciels demandent des écritures de fichiers. Elle n'attribue pas chaque écriture physique sur disque à un processus.

Les fenêtres sélectionnables vont de la dernière minute à l'année écoulée. Les entrées `svchost` incluent le nom des services hébergés lorsque Windows les expose.

Pour une attribution précise fondée sur ETW, exécutez le collecteur en tant que service LocalSystem installé, ou exécutez la collecte de développement avec élévation de privilèges. Si le démarrage d'ETW échoue, le collecteur consigne un avertissement et utilise les compteurs d'E/S cumulés des processus Win32, qui incluent aussi les E/S des canaux nommés et des périphériques et surestiment donc l'activité liée au disque.

Si une session ETW en cours s'arrête d'elle-même, le collecteur s'en aperçoit à l'échantillon suivant, consigne une erreur dans le journal des événements Application de Windows (source **DiskActivityMonitor.Service**), conserve les E/S déjà comptabilisées et démarre une nouvelle session ETW. Les E/S des processus entre l'arrêt de la session et son remplacement ne sont pas enregistrées ; le journal et `dam status` indiquent les deux horaires, ce qui permet d'identifier l'interruption. Si ETW ne peut pas être redémarré, ou s'arrête de nouveau moins d'une heure après un redémarrage, le collecteur passe aux compteurs Win32 jusqu'au redémarrage du service et déclenche l'alerte **Le suivi des écritures des processus est passé aux compteurs Win32**. `dam status` indique le mode de suivi utilisé et la dernière interruption.

### Pourquoi tant d'écritures sont attribuées à « System » {#why-so-much-is-attributed-to-system}

`System` est le noyau Windows lui-même (PID 4), et non une application. Ses écritures sont émises par des composants du noyau pour le compte de l'ensemble de la machine :

- le **gestionnaire de cache**, qui vide les pages modifiées par d'autres applications ;
- les mises à jour des **métadonnées et du journal NTFS** (`$Mft`, `$LogFile`, `$Bitmap`, `$UsnJrnl`) ;
- le **gestionnaire de mémoire**, qui écrit dans `pagefile.sys` ;
- les **pilotes** en mode noyau et les pilotes de filtre.

Le nom du processus ne permet donc pas d'identifier le travail effectué, contrairement au fichier cible.

### Quels fichiers un processus a écrits {#which-files-a-process-wrote}

Cliquez sur la petite icône d'information d'une ligne de **Principales demandes d'écriture des applications** pour ouvrir le détail par fichier de ce processus, ou placez le focus clavier sur l'icône et appuyez sur Entrée. Le survol de l'icône affiche uniquement son info-bulle. Pour chaque fichier, le détail indique sa part du volume, une classification (métadonnées NTFS, fichier d'échange, ruche du Registre, disque virtuel, index de recherche, Defender, journal d'événements, cliché instantané, temporaire, fichier journal, base de données, chemin réseau) et une ligne qui explique la cause de ce type d'écriture. Ouvert pour `System`, le détail affiche aussi l'explication sur le noyau ci-dessus.

Les mêmes données sont disponibles depuis la ligne de commande :

```powershell
dam files System --minutes 60 --count 15
```

L'attribution par fichier nécessite le collecteur ETW et se contrôle dans les Paramètres :

| Paramètre | Valeur par défaut | Signification |
|---|---|---|
| Enregistrer les fichiers écrits par chaque processus | activé | Commutateur principal de l'attribution par fichier. |
| Fichiers conservés par processus et par minute | 15 | Fichiers les plus actifs stockés pour chaque processus, chaque minute. |
| Minimum par fichier (KB/min) | 64 | Les fichiers qui restent en dessous de ce seuil sur une minute sont regroupés dans la ligne agrégée des autres fichiers. |
| Historique des fichiers (jours) | 30 | Les lignes par fichier sont bien plus nombreuses : elles expirent donc plus tôt que le cumul par processus. Configurable de 1 à 365 jours. |
| Fichiers suivis en mémoire | 20000 | Nombre maximal de fichiers distincts suivis entre deux échantillons. |
| Lignes chargées par page | 100 | Lignes de processus ou de fichiers ajoutées à chaque fois dans la vue de tous les disques. Configurable de 25 à 1000. |

En raison de ce seuil de taille, les fichiers listés représentent généralement la plupart des écritures logiques d'un processus, mais pas toutes ; la fenêtre modale indique la part exacte.

### Activité des fichiers sur tous les disques {#file-activity-across-disks}

Sélectionnez **Tous les fichiers** à côté de **Principales demandes d'écriture des applications** pour ouvrir la même vue d'analyse des fichiers sur l'ensemble des disques surveillés. Tous les disques sont sélectionnés à chaque ouverture de la vue. Utilisez les cases à cocher des disques pour conserver un seul disque ou n'importe quelle combinaison de disques, et **Tout sélectionner** pour rétablir la vue complète. Les chemins de fichiers sont enregistrés par lettre de lecteur : chaque lettre est donc proposée sous le disque qui la porte actuellement ; un disque qui n'est plus connecté n'apparaît que si aucun disque connecté n'utilise ses lettres.

Les lignes de fichiers, le graphique en anneau des parts par processus, la chronologie des écritures, la synthèse par type de fichier, les totaux et le texte de couverture sont tous actualisés à partir de la même sélection de disques. Les lignes agrégées incluent le nom du processus et le volume du disque, afin que l'auteur des écritures et leur destination restent visibles. L'appartenance à un disque est déterminée à partir des chemins normalisés par lettre de lecteur ; les chemins réseau, les chemins non montés et les enregistrements agrégés qui ne peuvent pas être associés à un disque physique ne sont pas inclus dans cette vue.

La vue ne demande et n'affiche initialement que le nombre de lignes défini par **Lignes chargées par page**. Sélectionnez **Afficher plus** pour ajouter la page suivante du classement sans reconstruire les lignes déjà affichées. Le pied de page indique combien de lignes sont chargées et s'il en reste d'autres. La modification du filtre de disques ou de la plage de temps ramène la liste à sa première page. Les totaux des processus et la chronologie restent agrégés sur toute la fenêtre sélectionnée ; la synthèse par type de fichier décrit les lignes chargées jusqu'ici.

### Analyses dans le détail par fichier {#analytics-in-the-per-file-breakdown}

Le bouton **Analyses** de l'en-tête du détail affiche ou masque une bande de graphiques au-dessus de la liste des fichiers :

- **Part des écritures par processus** : un graphique en anneau qui montre chaque processus ayant écrit pendant la fenêtre sélectionnée, le processus que vous avez ouvert étant détaché et mis en évidence. Le centre indique le total : vous voyez immédiatement si ce processus est le principal auteur des écritures ou un contributeur secondaire.
- **Volume d'écriture au fil du temps** : les écritures du processus lui-même, réparties sur la fenêtre (48 intervalles au maximum). Une barre isolée très haute correspond à une rafale ; une rangée régulière, à des écritures continues en arrière-plan. L'intervalle le plus chargé est mis en évidence.
- **Octets écrits par type de fichier** : les fichiers suivis, regroupés par extension. Ce graphique répond à la question « s'agit-il de journaux, de bases de données ou de fichiers temporaires ? » sans avoir à lire chaque chemin.

### Actions sur les lignes {#row-actions}

Chaque ligne de fichier comporte quatre actions à droite, et la même commande de copie dans son menu contextuel :

| Icône | Action | Remarques |
|---|---|---|
| Copier | Copier le chemin complet | Copie le chemin exact dans le Presse-papiers. Également disponible via **Copier le chemin complet** dans le menu contextuel. |
| Œil | Suivi en direct | Affiche en continu les nouvelles lignes à mesure qu'elles sont écrites. Désactivé pour les extensions binaires. |
| Dossier | Ouvrir le dossier contenant | Ouvre l'Explorateur de fichiers avec le fichier sélectionné. Désactivé pour les chemins que l'Explorateur ne peut pas atteindre. |
| Cadenas | Rechercher les handles ouverts | Liste les processus qui ont actuellement ce fichier ouvert. |
| Poubelle | Supprimer | Demande une confirmation, puis indique précisément pourquoi une suppression a échoué. |

Le **Suivi en direct** ouvre le fichier avec un accès partagé en lecture, en écriture et en suppression : il ne bloque donc jamais le processus qui écrit. Il initialise la vue avec les dernières lignes, puis interroge le fichier une fois par seconde. *Suivre* garde la ligne la plus récente visible et *Pause* fige l'affichage sans arrêter le processus qui écrit. Si le fichier est tronqué ou remplacé par rotation, la vue redémarre et l'indique. Les fichiers dont l'extension figure dans la liste des extensions binaires ne sont pas ouverts en tant que texte ; la visionneuse en explique la raison.

La sécurité du suivi repose sur une quantité de travail bornée, et non sur la taille totale du fichier. Le lecteur se positionne directement à la fin et ne décode que la fenêtre finale configurée : un journal de plusieurs gigaoctets ne nécessite donc pas de lire tout le fichier. Des tests contrôlés sur des fichiers partiellement alloués (sparse) de 1 MiB à 8 GiB ont montré un temps de lecture pratiquement constant avec une fenêtre de 512 KiB (environ 1 à 5 ms après préchauffage, pour environ 3 MiB d'allocation managée temporaire). Une fenêtre de 4 MiB allouait environ 24 MiB par lecture : 512 KiB reste donc la valeur par défaut prudente. L'affichage dispose d'un plafond distinct de 1 MiB de texte décodé pour les fichiers minifiés aux lignes extrêmement longues.

**Supprimer** n'utilise jamais la Corbeille. En cas d'échec, la raison est classée au lieu d'être affichée sous forme d'erreur brute :

| Résultat | Signification |
|---|---|
| Lecture seule | Le fichier possède l'attribut lecture seule. Retirez cet attribut et réessayez. |
| Accès refusé | Problème d'autorisation, de propriété ou d'élévation de privilèges. |
| Utilisé par un autre processus | Un autre processus détient un handle incompatible. |

Dans les deux derniers cas, un bouton **Trouver ce qui le verrouille** exécute Sysinternals Handle et indique les processus qui détiennent le fichier, avec leur PID. Sans droits d'administrateur, les handles appartenant à d'autres comptes sont invisibles, et l'application le signale au lieu d'afficher un « aucun résultat » trompeur.

### Sysinternals Handle {#sysinternals-handle}

**Tracer les handles ouverts**, dans le pied de page du détail, liste tous les fichiers, clés et objets que le processus a actuellement ouverts. Cette fonction et la recherche de verrou par fichier nécessitent `handle.exe`, que l'application recherche dans cet ordre :

1. À côté de la base de données de surveillance, dans `%ProgramData%\DiskActivityMonitor`.
2. Dans n'importe quel répertoire du `PATH`.

S'il est absent, l'application explique de quoi il s'agit et propose de le télécharger. Le téléchargement provient uniquement du point de terminaison HTTPS officiel de Sysinternals (`https://download.sysinternals.com/files/Handle.zip`) ; les redirections vers tout autre hôte sont refusées, seuls les exécutables Handle et le contrat de licence (EULA) sont extraits, et le résultat est stocké à côté de la base de données. Rien n'est installé à l'échelle du système et aucune élévation de privilèges n'est requise.

Handle n'énumère les handles appartenant à d'autres utilisateurs que lorsque Disk Activity Monitor lui-même s'exécute avec élévation de privilèges. Chaque traçage indique s'il a été exécuté avec élévation, afin qu'un résultat vide ne soit jamais mal interprété.

### Paramètres du suivi en direct {#live-tail-settings}

| Paramètre | Valeur par défaut | Signification |
|---|---|---|
| Extensions de fichiers binaires exclues du suivi en direct | Valeurs par défaut de Yagu pour les fichiers binaires, multimédias, les archives et les bases de données | Extensions jamais ouvertes en tant que texte par l'icône en forme d'œil. Séparées par des points-virgules. |
| Lignes affichées à l'ouverture | 200 | Dernières lignes chargées à l'ouverture du suivi. |
| Nombre maximal de lignes en mémoire tampon | 5000 | Plafond du nombre de lignes conservées, pour qu'un journal très actif ne puisse pas croître indéfiniment. |
| Maximum décodé par interrogation (KiB) | 512 | Limite chaque lecture, quelle que soit la taille totale du fichier ou celle d'une rafale d'ajouts. |
| Texte affiché maximal (KiB) | 1024 | Limite le texte décodé conservé, même lorsque les lignes sont extrêmement longues. |

**Restaurer les extensions par défaut** rétablit la liste fournie avec l'application. Si vous videz complètement la zone, la liste précédente est conservée au lieu de rendre tous les fichiers suivables.

### Taille de la base de données et compactage {#database-size-and-compaction}

Disk Activity Monitor surveille sa propre base de données et vous avertit lorsqu'elle dépasse un seuil.

| Paramètre | Valeur par défaut | Signification |
|---|---|---|
| Avertir au-delà de (GB) | 1 | Total de la base de données, de son journal WAL (write-ahead log) et de son index. Définissez 0 pour désactiver l'avertissement. |
| Répéter l'avertissement après (heures) | 12 | Intervalle minimal entre deux avertissements. |

L'avertissement propose **Compacter maintenant**, qui effectue un point de contrôle du journal WAL et exécute une commande SQLite `VACUUM`. La suppression de l'historique expiré ne fait que marquer des pages comme réutilisables : une base de données qui a purgé beaucoup de données reste donc volumineuse sur le disque jusqu'à sa reconstruction ; le compactage libère cet espace. Aucun historique n'est perdu, mais la reconstruction bloque brièvement le collecteur et peut prendre plusieurs minutes sur un fichier volumineux.

Si le tableau de bord est réduit, dans la zone de notification ou n'a pas le focus lorsque le seuil est franchi, l'avertissement arrive également sous forme de notification Windows avec un bouton **Compacter maintenant**. Le compactage s'exécute toujours dans le tableau de bord, et non dans le processus éphémère de la notification. Vous pouvez aussi compacter la base à tout moment depuis **Paramètres -> Taille de la base de données -> Compacter la base maintenant**.

---

## Règles de suspension automatique {#auto-suspend-rules}

La suspension automatique gèle tous les threads des processus correspondants dès que leurs demandes d'écriture logiques sur une heure glissante dépassent un seuil.

### Créer une règle {#create-a-rule}

1. Ouvrez les Paramètres.
2. Choisissez un processus déjà vu par le collecteur pour créer une règle portant sur son nom, ou recherchez un exécutable pour lier la règle à ce chemin exact.
3. Définissez le seuil en GB/heure.
4. Choisissez le comportement :
   - **Confirmation :** une notification vous demande confirmation avant la suspension.
   - **Auto (sans confirmation) :** le processus d'une règle à chemin exact est suspendu immédiatement, puis vous en êtes informé. Les règles portant sur un nom demandent toujours une confirmation.
5. Sélectionnez **Enregistrer les règles**.

### Suspendre depuis une alerte {#suspend-from-an-alert}

Une alerte concernant un seul processus qui écrit beaucoup propose un bouton **Suspendre `<process>`** et un sélecteur **Suspendre pendant** : 5 minutes, 15 minutes, 30 minutes, 1 heure ou jusqu'à ce que vous le repreniez. La valeur présélectionnée provient du paramètre **Suspendre pendant (minutes)** des Paramètres et vaut 30 minutes par défaut ; définissez-la sur `0` pour que les suspensions durent jusqu'à ce que vous les repreniez. La notification de confirmation déclenchée par une règle de suspension automatique propose le même sélecteur.

Lorsque l'intervalle choisi est écoulé, l'application reprend automatiquement le processus et publie une notification. Les suspensions choisies avec « Jusqu'à reprise manuelle » ne sont jamais levées automatiquement. Si une instance ne peut pas être reprise (par exemple parce que l'accès est refusé), elle reste dans la liste, la notification l'indique et l'application réessaie toutes les 5 minutes ; les instances reprises ou terminées quittent la liste.

Suspendre un processus déjà suspendu, par exemple depuis une notification plus ancienne, ne le suspend pas une seconde fois : Windows comptabilise les suspensions imbriquées, et une seule reprise laisserait le processus gelé. Les nouvelles instances du même programme sont ajoutées à l'entrée existante, et l'entrée conserve la plus tardive des deux heures de reprise, l'actuelle et la nouvelle (« Jusqu'à reprise manuelle » étant la plus tardive). Une règle de suspension automatique ne modifie jamais une entrée existante. Un processus suspendu par un autre outil est laissé tel quel et n'apparaît pas dans la liste : l'application ne reprend donc jamais une suspension qu'elle n'a pas effectuée.

### Reprendre un processus {#resume-a-process}

La carte **Processus suspendus** du tableau de bord liste tous les processus que cette application a suspendus, que ce soit par une règle de suspension automatique ou à votre demande. Chaque ligne indique l'origine, l'heure de la suspension et si la reprise est planifiée ou attend votre action, avec un bouton **Reprendre** ; **Tout reprendre** les libère tous ensemble. La même liste figure dans la section Actuellement suspendus des Paramètres, et les notifications de suspension comportent une action **Reprendre**.

### Consignes de sécurité {#safety-notes}

- Les règles créées à partir de la liste des processus vus correspondent au nom de l'image exécutable et peuvent affecter plusieurs processus portant ce nom. Les règles créées en choisissant un exécutable ne correspondent qu'au chemin de l'exécutable sélectionné.
- Les actions de reprise vérifient l'ID de processus, l'heure de création et le chemin de l'exécutable enregistrés, afin qu'un ID de processus réutilisé ou un exécutable portant le même nom ne soit pas repris par erreur. Un processus enregistré ne quitte la liste qu'une fois repris ou lorsqu'il est vérifié qu'il s'est terminé ; un processus qui ne peut être ni vérifié ni repris reste dans la liste.
- Si un enregistrement de suspension ancien ou endommagé ne contient pas d'identités exactes, la reprise échoue de manière sécurisée et conserve l'enregistrement au lieu de sélectionner un processus par son nom.
- Si l'application suspend un processus mais ne parvient pas à l'enregistrer dans sa base de données, elle reprend le processus et le signale dans une notification. Une règle de suspension automatique dont la tentative a échoué de cette façon, ou a été refusée (par exemple accès refusé), attend 5 minutes avant de réessayer sur ce processus. Si elle ne parvient pas non plus à le reprendre, la notification indique l'ID du processus ; reprenez-le dans le Moniteur de ressources (clic droit > Reprendre le processus) ou redémarrez-le.
- La suspension de processus système, de sécurité, de stockage ou du shell peut déstabiliser Windows ou interrompre des opérations sur les données.
- L'application de la zone de notification peut contrôler les processus ordinaires appartenant à l'utilisateur actuel. Les processus avec élévation de privilèges ou appartenant à d'autres utilisateurs peuvent nécessiter une instance de l'application exécutée avec élévation.
- Privilégiez le mode avec confirmation tant qu'une règle n'a pas été validée.

---

## Langue {#language}

Disk Activity Monitor est disponible en anglais, chinois (simplifié), hindi, espagnol, arabe, français, bengali, portugais, russe et indonésien, soit les dix langues les plus parlées en nombre total de locuteurs. Le tableau de bord, le menu de la zone de notification, les notifications, les alertes, la ligne de commande `dam`, le programme d'installation et ce guide sont tous traduits. Les traductions ont été réalisées avec l'aide d'outils de traduction automatique ; signalez les problèmes de formulation sous forme d'issues GitHub.

- **Par défaut :** l'application suit la langue d'affichage de Windows. Si Windows utilise une langue qui ne figure pas dans la liste, l'application utilise l'anglais. Les variantes régionales sont associées à leur langue : le français (Canada) utilise le français et le portugais (Portugal) le portugais.
- **Choisir une langue :** ouvrez **Paramètres -> Langue** et choisissez-en une. La modification s'applique immédiatement au tableau de bord ouvert, au menu de la zone de notification et aux notifications suivantes, et elle est enregistrée pour votre compte Windows. Choisissez **Langue d'affichage de Windows** pour suivre de nouveau la langue de Windows.
- **De droite à gauche :** en arabe, la disposition du tableau de bord est mise en miroir. Les graphiques conservent un axe du temps orienté de gauche à droite, et les chemins de fichiers restent écrits de gauche à droite.
- **Alertes :** le service collecteur rédige le texte de chaque alerte au moment où il la déclenche. Les alertes déclenchées après un changement de langue utilisent la nouvelle langue ; les alertes déjà enregistrées conservent la langue dans laquelle elles ont été rédigées. Lorsque plusieurs utilisateurs Windows se partagent l'ordinateur, le service utilise la langue de l'utilisateur dont le tableau de bord a démarré ou changé de langue le plus récemment.
- **Ligne de commande :** `dam` utilise la langue que vous avez enregistrée, ou celle de Windows si vous n'en avez choisi aucune. Définissez la variable d'environnement `DAM_LANGUAGE` sur un code de langue (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) pour la remplacer dans un seul shell, par exemple `$env:DAM_LANGUAGE = 'en'`. Les noms de commandes, les options et la sortie JSON ne sont jamais traduits.
- **Programme d'installation :** le programme d'installation choisit automatiquement la langue d'affichage de Windows et ne vous demande de choisir que s'il ne trouve pas de correspondance.
- Les **nombres et les dates** suivent les paramètres régionaux de Windows, quelle que soit la langue.

---

## Référence des paramètres {#settings-reference}

Les paramètres du collecteur à l'échelle de la machine sont stockés dans `%ProgramData%\DiskActivityMonitor\config.json`. Le service surveille ce fichier et recharge les modifications valides. Les fichiers mal formés et les fichiers de plus de 1 MiB sont ignorés, et les derniers paramètres valides connus sont conservés.

| Paramètre | Valeur par défaut | Signification |
|---|---:|---|
| `sampleIntervalSeconds` | `5` | Intervalle d'échantillonnage des disques physiques. |
| `dashboardRefreshSeconds` | `15` | Intervalle d'actualisation du tableau de bord. |
| `retentionDays` | `365` | Âge au-delà duquel les échantillons par minute et l'historique des alertes sont purgés. |
| `processMinMbPerMinute` | `0.5` | Seuil de bruit des processus, en MB décimaux par minute. |
| `ssdWarnGbPerHour` | `10` | Seuil d'avertissement SSD sur une heure, en GB décimaux. |
| `ssdWarnGbPerDay` | `100` | Seuil d'avertissement SSD sur 24 heures, en GB décimaux. |
| `ssdCriticalGbPerDay` | `250` | Seuil critique SSD sur 24 heures, en GB décimaux. |
| `processWarnGbPerHour` | `5` | Seuil d'écritures logiques pour un seul processus, en GB décimaux. |
| `allProcessesWarnGbPerHour` | `20` | Seuil d'écritures logiques combinées, en GB décimaux. |
| `alertCooldownMinutes` | `5` | Intervalle minimal de répétition pour une même règle et une même portée. |
| `enableControllerErrorAlerts` | `true` | Surveille l'événement 11 du fournisseur `disk` dans le journal Système. |
| `controllerErrorWindowDays` | `14` | Fenêtre d'agrégation des événements 11. |
| `controllerErrorWarnCount` | `3` | Nombre d'erreurs de contrôleur qui déclenche un avertissement. |
| `controllerErrorCriticalCount` | `10` | Nombre d'erreurs de contrôleur qui déclenche une alerte critique. |
| `defaultSsdTbw` | `150` | Borne inférieure de l'estimation utilisée lorsque le TBW est inconnu. |
| `defaultSsdTbwUpper` | `600` | Borne supérieure de l'estimation utilisée lorsque le TBW est inconnu. |
| `diskTbwRatings` | vide | Valeurs TBW inférieures ou exactes, par disque. |
| `diskTbwRatingsUpper` | vide | Valeurs TBW supérieures, par disque. |
| `defaultEnduranceAlert` | 1 an / 20 % / 80 % | Profil global : temps estimé avant la limite d'endurance, endurance restante indiquée par SMART et écritures cumulées en proportion du TBW nominal (`enableTbwConsumed`, `tbwConsumedPercent`). |
| `diskEnduranceAlertOverrides` | vide | Profils complets par disque qui remplacent les conditions d'endurance globales. |
| `diskMonitoring` | vide | Disques à surveiller ou non : `true` ou `false` par ID de disque. Pour les autres, c'est leur type qui décide. Voir [Disques surveillés](#monitored-drives). |
| `diskIdentities` | vide | Écrit lors de l'enregistrement d'un paramètre propre à un disque ou du disque de l'info-bulle de la zone de notification : indique à quel disque physique appartient chaque ID de disque, afin qu'une nouvelle base de données de surveillance attribue le même ID à ce disque. Les champs absents d'un enregistrement ultérieur sont repris de l'enregistrement précédent. |
| `highCoveragePercent` | `90` | Couverture de surveillance minimale requise pour les moyennes calendaires et les projections d'endurance. |
| `enduranceCoverageWindowDays` | `7` | Fenêtre d'historique glissante utilisée pour valider les projections d'endurance (1-365 jours). |
| `trackFileTargets` | `true` | Commutateur principal de l'attribution par fichier. |
| `fileTargetsPerProcessPerMinute` | `15` | Fichiers les plus actifs stockés par processus et par minute. |
| `fileTargetMinKbPerMinute` | `64` | Seuil par fichier, en KB décimaux, pour qu'une minute soit stockée. |
| `fileTargetRetentionDays` | `30` | Âge au-delà duquel les lignes par fichier sont purgées (1-365). |
| `fileTargetTrackingLimit` | `20000` | Fichiers distincts suivis en mémoire entre deux échantillons. |
| `fileTargetPageSize` | `100` | Lignes ajoutées par page dans l'activité des fichiers de tous les disques (25-1000). |
| `databaseSizeWarnGb` | `1` | Avertit lorsque la base de données, le WAL et l'index dépassent ensemble ce nombre de GB décimaux. `0` désactive l'avertissement. |
| `databaseSizeAlertCooldownHours` | `12` | Intervalle minimal entre deux avertissements de taille de la base de données. |
| `alertLanguage` | Windows | Code de la langue dans laquelle le collecteur rédige le texte des nouvelles alertes. Le tableau de bord le définit sur la langue choisie par son utilisateur ; vide correspond à la langue d'affichage Windows du compte du service. |
| `binaryExtensions` | voir ci-dessous | Extensions jamais ouvertes en tant que texte par le suivi en direct. |
| `tailInitialLines` | `200` | Dernières lignes chargées à l'ouverture d'un suivi en direct. |
| `tailMaxLines` | `5000` | Nombre maximal de lignes conservées par le suivi en direct. |
| `tailMaxReadKb` | `512` | Nombre maximal de KiB décodés par une lecture initiale ou incrémentielle du suivi. |
| `tailMaxBufferKb` | `1024` | Nombre maximal approximatif de KiB de texte UTF-16 décodé conservés dans la visionneuse. |
| `liveGraphRetentionMinutes` | `15` | Échantillons détaillés des disques physiques conservés pour le graphique en direct (1-120). |

`binaryExtensions` est une liste séparée par des points-virgules, initialisée à partir des extensions binaires, ignorées et d'archives définies par défaut dans Yagu : les exécutables, fichiers multimédias, polices, documents, bases de données, fichiers de vidage et archives sont ainsi tous exclus du suivi en direct. Modifiez-la dans **Paramètres -> Suivi de fichier en direct**, où **Restaurer les extensions par défaut** rétablit la liste fournie avec l'application.

Privilégiez le tableau de bord ou la ligne de commande plutôt qu'une modification manuelle. Si vous modifiez le JSON à la main, respectez la syntaxe JSON et conservez les types numériques et booléens.

Les préférences de comportement de session et d'utilisation du réseau sont stockées par utilisateur Windows dans `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json`.

| Paramètre | Valeur par défaut | Signification |
|---|---:|---|
| `enableNotifications` | `true` | Affiche les notifications d'alerte sur le bureau pour cet utilisateur. |
| `enableTbwWebLookup` | `true` | Active la recherche web du TBW nominal pour cet utilisateur. |
| `suppressTbwOnlineSetupPrompt` | `false` | Désactive, pour cet utilisateur, la proposition de configuration guidée de la recherche au démarrage. |
| `webSearchProvider` | `serper` | Moteur `serper` ou `google` de cet utilisateur. |
| `tbwLookupMethod` | `FoundryLocal` | Vérification `FoundryLocal` ou analyse dégradée `SerperOnly`. |
| `tbwLookupModel` | automatique | Remplacement facultatif, par utilisateur, du modèle Foundry Local. |
| `autoSuspendRules` | vide | Règles autorisées à suspendre des processus dans la session de cet utilisateur. |
| `chartColors` | vide | Couleurs personnalisées par graphique et par disque ou mesure, au format `#RRGGBB`. |
| `collapsedPanels` | vide | ID des panneaux du tableau de bord et des paramètres que cet utilisateur a réduits. |
| `trayDiskId` | automatique | Disque dont l'info-bulle de la zone de notification affiche les écritures du jour ; vide désigne le SSD qui contient Windows. |
| `trayDiskIdentity` | vide | Numéro de série, identifiant unique, taille et modèle de ce disque au moment où il a été choisi ; le choix est ignoré si le disque désormais enregistré sous `trayDiskId` le contredit. |
| `language` | Windows | Code de la langue du tableau de bord et de la ligne de commande de cet utilisateur (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) ; vide suit la langue d'affichage de Windows. |

Au premier lancement après une mise à niveau depuis une version où ces paramètres étaient définis à l'échelle de la machine, les préférences de notification et de recherche en ligne sont copiées dans le fichier de l'utilisateur actuel. Les anciennes règles de suspension automatique ne sont pas importées ; recréez-les délibérément dans le tableau de bord de chaque utilisateur.

---

## Guide de la ligne de commande {#command-line-guide}

Pendant le développement, utilisez le script utilitaire du dépôt :

```powershell
.\dam.ps1 <command> [options]
```

Les versions installées ou publiées peuvent appeler `dam.exe` directement.

### État et inventaire {#status-and-inventory}

```powershell
.\dam.ps1 status
.\dam.ps1 disks
.\dam.ps1 summary --all
.\dam.ps1 summary --disk 0
.\dam.ps1 disks exclude 1
.\dam.ps1 disks include 1
```

`--disk` attend la valeur de la colonne **ID** de `dam disks`. Cet ID reste attaché au disque physique : après l'ajout, le retrait ou la renumérotation de disques, il peut donc différer du numéro de disque Windows actuel. Les disques qui ne sont plus connectés sont listés comme **non connecté**.

`dam disks include` [surveille](#monitored-drives) les disques dont vous donnez les ID, par exemple un disque dur, et `dam disks exclude` cesse de les surveiller. Un disque exclu est listé comme **non surveillé**.

`dam status` affiche également la ligne **Suivi processus**, qui indique si le collecteur attribue les E/S aux processus avec ETW ou avec les compteurs Win32 de secours, et depuis quand. Après un arrêt spontané de la session ETW, la ligne **Dernière coupure** en indique la raison et précise si ETW a été redémarré ou si le collecteur est passé aux compteurs de secours.

### Activité des processus {#process-activity}

```powershell
.\dam.ps1 top --minutes 60 --count 15
.\dam.ps1 process Code
.\dam.ps1 trends --range hour --count 24 --disk 0
```

Placez entre guillemets les noms de processus qui contiennent des espaces.

### Endurance {#endurance}

```powershell
.\dam.ps1 endurance --all
.\dam.ps1 endurance --disk 0
```

### Alertes {#alerts}

```powershell
# Outstanding/non-dismissed alerts
.\dam.ps1 alerts

# Include acknowledged/dismissed alerts
.\dam.ps1 alerts --all --count 100 --full

# Acknowledge/dismiss selected records
.\dam.ps1 ack 120 121

# Acknowledge all records
.\dam.ps1 ack --all
```

La ligne de commande conserve le terme historique **acquitter** (acknowledge) pour désigner l'état de la base de données qui correspond au masquage dans le tableau de bord.

### Sourdine {#snooze}

```powershell
.\dam.ps1 snooze list
.\dam.ps1 snooze process Code 1h
.\dam.ps1 snooze all 30m
.\dam.ps1 snooze clear Code
.\dam.ps1 snooze clear --global
.\dam.ps1 snooze clear --all
```

Exemples de durées : `30m`, `1h`, `1d`, `1w`.

### Configuration {#configuration}

```powershell
.\dam.ps1 config get
.\dam.ps1 config get ssdWarnGbPerHour
.\dam.ps1 config set ssdWarnGbPerHour 20
```

Modifiez les préférences de notification, de recherche en ligne et de suspension automatique dans le tableau de bord ; il ne s'agit pas de paramètres de ligne de commande à l'échelle de la machine.

### Tableau de bord en direct dans le terminal {#live-terminal-dashboard}

```powershell
.\dam.ps1 watch --interval 5
```

Appuyez sur `Ctrl+C` pour arrêter la surveillance.

---

## Fichiers, confidentialité et sauvegarde {#files-privacy-and-backup}

### Fichiers à l'échelle de la machine {#machine-wide-files}

`%ProgramData%\DiskActivityMonitor\`

| Fichier | Rôle |
|---|---|
| `diskactivity.db` | Base de données SQLite contenant les disques, les agrégats par minute, les alertes, les mises en sourdine et l'état des processus suspendus. |
| `diskactivity.db-wal` / `diskactivity.db-shm` | Fichiers auxiliaires du mode WAL de SQLite, qui peuvent exister tant que des processus sont actifs. |
| `config.json` | Configuration à l'échelle de la machine. |
| `toast-error.log` | Erreurs de l'application de la zone de notification et des notifications, consignées dans la mesure du possible ; créé uniquement si nécessaire. |
| `logs\` | Répertoire réservé aux journaux de l'application. |

### Fichiers par utilisateur {#per-user-files}

| Fichier | Rôle |
|---|---|
| `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json` | Préférences de notification, de recherche et de suspension automatique, propres à chaque utilisateur. |
| `%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json` | Valeurs des clés API protégées par DPAPI et identifiant Google CSE, qui n'est pas secret. |

Le programme d'installation fixe les binaires du service dans le répertoire Program Files attendu. Il ouvre les répertoires avec des handles qui ne suivent pas les liens, rejette les points d'analyse d'après les métadonnées des handles, conserve l'identité du répertoire pendant qu'il applique la propriété et les ACL protégées, et n'accorde aux utilisateurs standard qu'un accès en lecture et en exécution au code du service. L'installation et la désinstallation n'arrêtent que l'exécutable de la zone de notification situé à ce chemin exact. Les requêtes Foundry Local n'acceptent que des points de terminaison de bouclage (loopback), ne suivent pas les redirections HTTP et n'utilisent pas de proxy système. Les requêtes de recherche authentifiées rejettent également les redirections, afin que les en-têtes contenant la clé API ne puissent pas passer d'une origine à une autre. La base de données partagée de `%ProgramData%` et la configuration de la machine acceptent toujours les écritures de l'application de la zone de notification et de la ligne de commande ; elles ne constituent pas une frontière permettant de détecter les falsifications entre des comptes locaux qui ne se font pas mutuellement confiance : un autre utilisateur local peut modifier la télémétrie ou provoquer un déni de service, mais il ne peut ni modifier le code protégé du service ni lire les secrets DPAPI d'un autre utilisateur. Les préférences sensibles pour la sécurité, qui concernent le contrôle des processus et l'utilisation du réseau, sont donc stockées uniquement dans le fichier propre à chaque utilisateur.

### Sauvegarde {#backup}

Pour obtenir une copie cohérente de la base de données :

1. Arrêtez le service `DiskActivityMonitor`.
2. Quittez l'application de la zone de notification.
3. Copiez l'intégralité du répertoire `%ProgramData%\DiskActivityMonitor`.
4. Redémarrez le service et l'application de la zone de notification.

Sauvegardez également les fichiers de paramètres et de secrets propres à l'utilisateur si ces préférences doivent suivre le même compte Windows. Les clés protégées par DPAPI ne peuvent généralement pas être transférées vers un autre compte Windows ; saisissez-les de nouveau sur ce compte.

---

## Dépannage {#troubleshooting}

### Le tableau de bord indique qu'aucun disque n'est détecté {#dashboard-says-no-disks-are-detected}

- Vérifiez que le service est en cours d'exécution :

  ```powershell
  Get-Service DiskActivityMonitor
  ```

- Ouvrez `%ProgramData%\DiskActivityMonitor` et vérifiez que `diskactivity.db` existe.
- Attendez au moins un intervalle d'échantillonnage.
- Redémarrez le service si du matériel de stockage a été ajouté ou retiré et n'apparaît pas après une nouvelle analyse.

### Les graphiques sont vides {#charts-are-empty}

Les compartiments d'une minute ont besoin de temps pour s'accumuler. Attendez plusieurs minutes, sélectionnez le disque attendu et utilisez Actualiser. Vérifiez l'état du service avec `dam status`.

### La couverture d'un disque est faible alors que le service est en cours d'exécution {#one-drives-coverage-is-low-while-the-service-is-running}

Le service n'a pas pu lire les compteurs de performances `PhysicalDisk` de ce disque pendant une partie de la période : ces minutes sont donc exclues de la couverture et du rythme d'écriture du disque. Recherchez dans le journal des événements Application de Windows un avertissement de la source **DiskActivityMonitor.Service** qui indique le disque et l'erreur de compteur. Si les compteurs restent défaillants, leur reconstruction (`lodctr /R` depuis une invite avec élévation de privilèges) suivie d'un redémarrage du service peut rétablir les mesures.

### Les totaux des processus sont absents ou anormalement élevés {#process-totals-are-absent-or-unexpectedly-high}

- Installez et exécutez le collecteur en tant que service Windows pour bénéficier d'un accès ETW avec élévation de privilèges.
- Lorsque ETW n'est pas disponible, les compteurs de secours incluent des handles qui ne correspondent pas à des fichiers, comme les canaux nommés et les périphériques.
- Exécutez `dam status` et vérifiez la ligne **Suivi processus** : si elle indique les compteurs Win32 après une alerte **Le suivi des écritures des processus est passé aux compteurs Win32**, redémarrez le service pour revenir à ETW.
- Les totaux des processus sont des demandes logiques, et non des écritures physiques sur disque.

### Les données SMART sont indisponibles {#smart-data-is-unavailable}

- Assurez-vous que le service s'exécute avec élévation de privilèges ou en tant que LocalSystem.
- Les couches USB, RAID, Espaces de stockage et disques virtuels peuvent masquer les données SMART.
- Essayez une connexion de stockage directe si c'est possible.
- Considérez Limité/Indisponible comme une absence de preuve, et non comme un résultat sain.

### L'alerte d'erreur de contrôleur indique le mauvais volume {#controller-error-alert-names-the-wrong-volume}

Les enregistrements de l'événement Windows 11 identifient `HarddiskN`. Les numéros des disques amovibles ou USB peuvent changer après une reconnexion. L'alerte conserve le chemin de périphérique d'origine de l'événement, mais affiche la correspondance de volume **actuelle**, et **Lancer une analyse SMART en direct** analyse le disque actuellement connecté sous ce numéro. Vérifiez le numéro de disque et l'horodatage des événements avant d'agir.

### La recherche en ligne du TBW ne peut pas s'exécuter {#online-tbw-lookup-cannot-run}

Vérifiez les points suivants :

1. **Rechercher sur le web le TBW nominal de chaque SSD au démarrage** est coché dans les paramètres du tableau de bord de cet utilisateur.
2. Le fournisseur sélectionné dans **Moteur de recherche** est **serper** pour les nouvelles configurations.
3. Une clé Serper est enregistrée dans la configuration guidée, ou la variable `SERPER_API_KEY` est définie.
4. Pour la **Vérification par Foundry Local**, Foundry Local et un modèle adapté sont installés. Si Foundry est absent, utilisez **Installer Foundry Local** dans la fenêtre modale de recherche ; cela nécessite le Gestionnaire de package Windows (`winget`).
5. Pour l'**Analyse des preuves Serper uniquement**, le moteur est verrouillé sur Serper ; ni Foundry ni un modèle local ne sont nécessaires.
6. L'accès à Internet autorise l'API de recherche sélectionnée.

Si aucun résultat vérifié n'est trouvé, ne supposez pas que la valeur du modèle le plus proche s'applique. Saisissez manuellement la valeur du fabricant lorsque vous la connaissez.

### Les notifications n'apparaissent pas {#notifications-do-not-appear}

- Vérifiez que les notifications sont activées (**Afficher les notifications du bureau Windows**) dans les paramètres du tableau de bord de cet utilisateur.
- Vérifiez les paramètres de notification de Windows ainsi que l'Assistant de concentration ou le mode Ne pas déranger.
- Vérifiez que l'application de la zone de notification est en cours d'exécution.
- Examinez `%ProgramData%\DiskActivityMonitor\toast-error.log` s'il existe.

### La suspension automatique signale un accès refusé {#auto-suspend-reports-access-denied}

La cible s'exécute probablement avec élévation de privilèges ou sous un autre compte. N'exécutez l'application de la zone de notification avec élévation que si le contrôle des processus est nécessaire et que vous en comprenez l'impact sur la sécurité.

### La base de données est occupée ou le WAL est volumineux {#database-is-busy-or-wal-is-large}

Le mode WAL de SQLite permet au service et à l'application de la zone de notification de partager les données. Le collecteur effectue des points de contrôle périodiquement et lors de son arrêt. Fermez les programmes qui lisent la base et redémarrez le service pour permettre un point de contrôle propre. Ne supprimez pas uniquement le WAL pendant que des processus utilisent la base de données.

### Diagnostics du service {#service-diagnostics}

Vérifications utiles :

```powershell
Get-Service DiskActivityMonitor
sc.exe query DiskActivityMonitor
.\dam.ps1 status
Get-WinEvent -LogName System -MaxEvents 100 |
  Where-Object ProviderName -eq 'disk'
```

Lorsqu'il est exécuté de manière interactive, le collecteur écrit des journaux structurés dans sa console. Lorsqu'il s'exécute en tant que service Windows, ses messages d'hébergement et de cycle de vie peuvent aussi être consultés dans l'Observateur d'événements de Windows, le cas échéant.

---

## Désinstallation et réinitialisation {#uninstall-and-reset}

### Programme de désinstallation fourni {#packaged-uninstaller}

Le programme de désinstallation fourni demande s'il faut conserver les paramètres en vue d'une future réinstallation. Si vous choisissez de ne pas les conserver, le fichier `config.json` de la machine et le fichier `user-settings.json` du compte Windows qui lance la désinstallation sont supprimés ; l'historique de surveillance et les clés API protégées par DPAPI sont conservés. Un programme d'installation ultérieur détecte les paramètres conservés de la machine ou du compte actuel et demande s'il faut les réutiliser. Les valeurs existantes sont conservées, tandis que les paramètres introduits par la nouvelle version reçoivent leurs valeurs par défaut actuelles.

### Désinstallation par script {#scripted-uninstall}

Exécutez avec élévation de privilèges :

```powershell
.\scripts\uninstall.ps1
```

Le script supprime le service et le raccourci de démarrage, et ferme l'application de la zone de notification. Il conserve volontairement l'historique de surveillance et les paramètres.

### Supprimer toutes les données {#remove-all-data}

Après la désinstallation, et après avoir vérifié que les processus du service et de l'application de la zone de notification sont arrêtés, supprimez :

- `%ProgramData%\DiskActivityMonitor`
- `%LOCALAPPDATA%\DiskActivityMonitor` pour chaque utilisateur dont les secrets de recherche doivent être supprimés

La suppression du répertoire de données efface définitivement l'historique, les alertes, les mises en sourdine, la configuration et l'état de suspension enregistré.

---

## Flux de travail de développement et de publication {#developer-and-release-workflows}

### Compiler et tester {#build-and-test}

```powershell
dotnet build .\DiskActivityMonitor.slnx -c Release
dotnet test .\tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj -c Release
```

### Compiler les programmes d'installation {#build-installers}

Compilez les versions x64 et x86 avec un même numéro de version et un récapitulatif consolidé :

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0
```

Chaque exécution hors aperçu compile d'abord la solution complète, puis exécute l'ensemble de la suite de tests. Le processus s'arrête avant la planification Git, la publication ou la compilation des programmes d'installation si l'une de ces deux étapes échoue.

Aperçu sans modifier de fichiers :

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf
```

Compiler une architecture spécifique :

```powershell
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0
```

### Valider, pousser et publier {#commit-push-and-release}

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit
.\scripts\build-all-installers.ps1 -Push
```

`-Commit` et `-Push` tentent de créer des commits ciblés par domaine fonctionnel. Le script conserve les modifications déjà indexées comme premier commit, puis regroupe les modifications restantes par fichier entier. Il ne crée jamais automatiquement de blocs de modifications partiels au sein d'un fichier. Les renommages possibles et les autres expansions de chemin ambiguës sont regroupés dans un commit de version résiduel.

Avec `-Push`, si `-Version` est omis, le numéro de correctif de la dernière étiquette stable locale, de la dernière étiquette sur origin ou de la dernière version GitHub, brouillons compris, est incrémenté (par exemple, `v1.5.0` devient `v1.5.1`). Passez `-Version` pour remplacer cette sélection. Le script demande ensuite si la version GitHub doit être :

- **Draft** (brouillon) : téléversée pour relecture, sans publication officielle.
- **Published** (publiée) : publiée officiellement et marquée comme la plus récente.

Pour une exécution sans surveillance :

```powershell
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Published
.\scripts\build-all-installers.ps1 -Push -SkipRelease
```

Le générateur de niveau inférieur reste disponible dans `installer\build-installer.ps1` pour créer directement les packages x64/x86.

### Publier le site de téléchargement authentifié {#publish-the-authenticated-download-site}

Le processus de publication sur Azure est distinct des versions GitHub (GitHub Releases) :

```powershell
.\scripts\publish-to-azure.ps1 -Version 1.5.0
```

Il compile les programmes d'installation x64/x86, crée un fichier ZIP portable x64, charge les artefacts et met à jour de façon ciblée uniquement la carte Disk Activity Monitor du site statique existant.
