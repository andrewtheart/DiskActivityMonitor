; Disk Activity Monitor setup - French (fr) custom messages, translated from DiskActivityMonitor.en.isl (the source of truth).
;
; Every language listed in [Languages] of DiskActivityMonitor.iss has a copy of this file named
; DiskActivityMonitor.<code>.isl. To translate, replace the text after '=' and keep:
;   - every key name exactly as it is (no language prefix), one message per line;
;   - every %1, %2 ... placeholder, each exactly once; move them to where your grammar needs them.
;     The comment above each key says what they contain;
;   - %n (line break) and %n%n (blank line between paragraphs) in the same places;
;   - exactly one '&' in button captions that have one (it marks the keyboard accelerator);
;   - "Disk Activity Monitor" (the product name), PowerShell, Program Files, ProgramData,
;     services.msc, SSD/HDD and API untranslated;
;   - UTF-8 encoding WITH a byte order mark (BOM), or non-ASCII text will be garbled.
; Inno Setup's own wizard texts come from the language's wizard messages file, not from here.

[CustomMessages]

; [Tasks] checkbox on the "Select Additional Tasks" wizard page.
Task_AutoStart=Lancer automatiquement l'icône de la zone de notification à l'ouverture de session (tous les utilisateurs)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Créer un raccourci sur le Bureau pour le tableau de bord
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Ouvrir le dossier de données
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Inscription du service Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Démarrage du service...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Collecte les tendances de lecture/écriture des SSD et HDD pour préserver l'endurance des disques.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Lancer %1 maintenant

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Préparation de Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=Le programme d'installation sécurise les dossiers et remplace l'installation existante.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Vérification de la cible d'installation...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Validation de la cible d'installation...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Vérification des dossiers de l'application...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Validation du répertoire Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Sécurisation du répertoire de l'application...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Sécurisation du répertoire du service...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Sécurisation du répertoire du tableau de bord (zone de notification)...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Vérification du répertoire des données de surveillance...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Validation du répertoire ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Sécurisation du répertoire des données de surveillance...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Fermeture du tableau de bord de la zone de notification en cours d'exécution...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Arrêt du service collecteur...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=En attente de l'arrêt du service collecteur...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Suppression de l'ancien service collecteur...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=En attente de la fin de la suppression du service...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Application de votre choix concernant les paramètres...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Application de votre choix concernant la base de données...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 octets
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Taille : %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Collecte depuis : %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Dernière mise à jour : %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=Une base de données de surveillance d'une installation précédente a été trouvée
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%n« Conserver les données existantes » continue d'enrichir cet historique : vos tendances, votre historique d'endurance et votre journal d'alertes sont conservés.%n%n« Supprimer les données existantes » crée une nouvelle base de données vide. Le fichier existant est renommé avec un horodatage, à côté de la nouvelle base, pour que vous puissiez l'examiner ou le supprimer vous-même ; le programme d'installation n'efface pas votre historique.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=Cette opération remplace la base de données de surveillance active par une nouvelle base vide. Vos tendances, votre historique d'endurance et votre journal d'alertes n'apparaîtront plus dans l'application. La base existante est renommée avec un horodatage à côté de la nouvelle ; le programme d'installation ne l'efface pas.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Des paramètres d'une installation précédente ont été trouvés
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Des paramètres de l'ordinateur, des préférences du compte actuel ou des identifiants d'API sont déjà présents.%n%n« Conserver les données existantes » réutilise vos valeurs enregistrées. Les paramètres ajoutés par cette version utilisent leurs nouvelles valeurs par défaut.%n%n« Supprimer les données existantes » repart des paramètres par défaut et supprime les identifiants d'API enregistrés. Votre historique de surveillance n'est pas concerné par ce choix.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=Cette opération supprime les paramètres existants de l'ordinateur, les préférences du compte actuel et les identifiants d'API enregistrés. L'historique de surveillance n'est pas supprimé.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Supprimer les données existantes
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Conserver les données existantes
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nVoulez-vous vraiment continuer ?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=Installation de %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=Disk Activity Monitor doit être fermé pour que l'installation puisse continuer
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=Le programme d'installation a détecté que le tableau de bord de la zone de notification ou le service collecteur est en cours d'exécution. Ils doivent être arrêtés avant que le programme d'installation n'écrive les nouveaux fichiers de l'application.%n%nChoisissez « Fermer automatiquement et continuer » pour que le programme d'installation les arrête maintenant. Ou fermez vous-même le tableau de bord et arrêtez le service Disk Activity Monitor, puis cliquez sur « Je les ai fermés - continuer ».
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Fermer automatiquement et continuer
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=Je les ai fermés - continuer
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor est toujours en cours d'exécution.%n%nFermez le tableau de bord de la zone de notification et arrêtez le service Disk Activity Monitor, puis cliquez à nouveau sur « Je les ai fermés - continuer ».

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=Le programme d'installation a refusé de remplacer une base de données atteinte par un point d'analyse :%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=Le programme d'installation n'a pas pu renommer la base de données existante :%n%1%n%nFermez tout ce qui l'utilise (y compris le tableau de bord de la zone de notification) et relancez l'installation.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Le programme d'installation a refusé d'utiliser Program Files, car il s'agit d'un point d'analyse.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=Pour la sécurité du service, Disk Activity Monitor doit être installé exactement dans :%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=Le programme d'installation a refusé d'utiliser un répertoire de l'application, du service ou du tableau de bord qui est un point d'analyse.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=Le programme d'installation n'a pas pu extraire son outil de sécurisation des répertoires : %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=Le programme d'installation n'a pas pu valider ou sécuriser ce répertoire sans suivre de points d'analyse :%n%1%nCode de sortie de l'outil de sécurisation : %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=Le programme d'installation n'a pas pu créer le répertoire de l'application :%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=Le programme d'installation a refusé de sécuriser un répertoire de l'application qui est un point d'analyse.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=Le programme d'installation a refusé d'utiliser ProgramData, car il s'agit d'un point d'analyse.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=Le programme d'installation a refusé d'utiliser le répertoire de données, car il s'agit d'un point d'analyse :%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=Le programme d'installation n'a pas pu créer le répertoire de données :%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=Le programme d'installation a refusé de sécuriser le répertoire de données, car il est devenu un point d'analyse :%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Le programme d'installation ne peut pas utiliser le répertoire de données de Disk Activity Monitor, car il s'agit d'un point d'analyse.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=Le programme d'installation n'a pas pu inspecter ou arrêter en toute sécurité le processus du tableau de bord installé. Code de sortie PowerShell : %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=Le programme d'installation n'a pas pu inspecter les processus Disk Activity Monitor installés.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=Le programme d'installation n'a pas pu inspecter les processus Disk Activity Monitor installés. Code de sortie PowerShell : %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=L'installation a été annulée avant la fermeture de l'application en cours d'exécution.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=Le programme d'installation a refusé de supprimer un fichier de paramètres qui est un point d'analyse :%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=Le programme d'installation n'a pas pu supprimer le fichier de paramètres. Fermez les programmes qui l'utilisent :%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=Le programme d'installation a refusé de supprimer des paramètres via un point d'analyse :%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=Le programme d'installation n'a pas pu désinscrire le service « %1 » existant.%nUne suppression reste en attente tant que quelque chose maintient le service ouvert.%n%nFermez la console Services (services.msc) et le Gestionnaire des tâches, puis relancez l'installation.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=Le programme d'installation a terminé la copie des fichiers, mais le service « %1 » n'est pas inscrit.%n%nLa collecte ne fonctionnera pas tant qu'il n'existera pas. Relancez l'installation ou inscrivez-le manuellement avec :%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=Voulez-vous conserver vos paramètres Disk Activity Monitor pour une réinstallation ultérieure ?%n%nChoisissez Oui pour les conserver, ou Non pour supprimer les paramètres de l'ordinateur, les préférences et les identifiants d'API enregistrés pour ce compte Windows.%n%nVotre historique de surveillance restera sur cet ordinateur dans les deux cas.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nVous pouvez supprimer les fichiers manuellement après avoir vérifié leurs chemins.
