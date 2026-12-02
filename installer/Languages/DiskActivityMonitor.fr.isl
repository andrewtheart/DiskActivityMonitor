; Translation pending: copy of DiskActivityMonitor.en.isl
; Disk Activity Monitor setup - English custom messages. This file is the source of truth.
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
Task_AutoStart=Start the tray icon automatically at sign-in (all users)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Create a desktop shortcut for the dashboard
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Open data folder
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Registering Windows service...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Starting service...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Collects SSD/HDD read-write trends to protect drive endurance.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Launch %1 now

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Preparing Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=Setup is securing folders and replacing the existing installation.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Checking the installation target...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Validating the installation target...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Checking application folders...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Validating the Program Files directory...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Securing the application directory...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Securing the service directory...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Securing the tray directory...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Checking the monitoring data directory...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Validating the ProgramData directory...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Securing the monitoring data directory...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Closing the existing tray application...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Stopping the collector service...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=Waiting for the collector service to stop...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Removing the previous collector service...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=Waiting for service removal to complete...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Applying your settings choice...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Applying your database choice...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 bytes
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Size: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Collecting since: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Last updated: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=A monitoring database from a previous installation was found
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%nKeep existing data continues adding to this history, so your trends, endurance history, and alert log carry over.%n%nDelete existing data starts a new, empty database. The existing file is renamed with a timestamp beside it so you can inspect or remove it yourself; setup does not erase your history.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=This replaces the active monitoring database with a new, empty database. Your trends, endurance history, and alert log will no longer appear in the app. The existing database is renamed with a timestamp beside the new one; setup does not erase it.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Settings from a previous installation were found
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Machine settings, current-account preferences, or API credentials are already present.%n%nKeep existing data reuses your saved values. Settings added by this version use their new defaults.%n%nDelete existing data starts from default settings and will remove saved API credentials. Your monitoring history is not affected by this choice.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=This deletes the existing machine settings, current-account preferences, and saved API credentials. Monitoring history is not deleted.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Delete existing data
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Keep existing data
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nAre you sure you want to continue?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=%1 Setup
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=Disk Activity Monitor must close before setup continues
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=Setup detected the tray dashboard or collector service running. They must be stopped before setup writes the new application files.%n%nChoose Close automatically to let setup stop them now. Or close the tray and stop the Disk Activity Monitor service yourself, then click I've closed them - continue.
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Close automatically and continue
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=I've closed them - continue
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor is still running.%n%nClose the tray dashboard and stop the Disk Activity Monitor service, then click I've closed them - continue again.

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=Setup refused to replace a database reached through a reparse point:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=Setup could not rename the existing database:%n%1%n%nClose anything using it (including the tray dashboard) and run setup again.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Setup refused to use Program Files because it is a reparse point.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=For service security, Disk Activity Monitor must be installed exactly at:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=Setup refused to use an application, service, or tray directory that is a reparse point.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=Setup could not extract its directory security helper: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=Setup could not validate or secure this directory without following reparse points:%n%1%nSecurity helper exit code: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=Setup could not create the application directory:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=Setup refused to secure an application directory that is a reparse point.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=Setup refused to use ProgramData because it is a reparse point.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=Setup refused to use the data directory because it is a reparse point:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=Setup could not create the data directory:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=Setup refused to secure the data directory because it became a reparse point:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Setup cannot use the Disk Activity Monitor data directory because it is a reparse point.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=Setup could not safely inspect or stop the installed tray process. PowerShell exit code: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=Setup could not inspect the installed Disk Activity Monitor processes.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=Setup could not inspect the installed Disk Activity Monitor processes. PowerShell exit code: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=Setup was canceled before the running application was closed.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=Setup refused to delete a settings file that is a reparse point:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=Setup could not remove the settings file. Close any programs using it:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=Setup refused to delete settings through a reparse point:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=Setup could not unregister the existing "%1" service.%nA deletion stays pending while something still holds the service open.%n%nClose the Services console (services.msc) and Task Manager, then run setup again.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=Setup finished copying files, but the "%1" service is not registered.%n%nCollection will not run until it exists. Run setup again, or register it manually with:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=Do you want to keep your Disk Activity Monitor settings for a future reinstall?%n%nChoose Yes to keep them, or No to delete the machine settings, preferences, and saved API credentials for this Windows account.%n%nYour monitoring history will remain on this computer either way.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nYou can remove the files manually after checking their paths.
