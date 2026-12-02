; Disk Activity Monitor setup - Spanish (es) custom messages, translated from DiskActivityMonitor.en.isl (the source of truth).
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
Task_AutoStart=Iniciar el icono de la bandeja automáticamente al iniciar sesión (todos los usuarios)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Crear un acceso directo del panel en el escritorio
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Abrir la carpeta de datos
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Registrando el servicio de Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Iniciando el servicio...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Recopila las tendencias de lectura y escritura de SSD/HDD para proteger la resistencia de las unidades.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Iniciar %1 ahora

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Preparando Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=El programa de instalación está protegiendo las carpetas y reemplazando la instalación existente.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Comprobando el destino de la instalación...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Validando el destino de la instalación...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Comprobando las carpetas de la aplicación...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Validando el directorio Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Protegiendo el directorio de la aplicación...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Protegiendo el directorio del servicio...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Protegiendo el directorio de la bandeja...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Comprobando el directorio de datos de supervisión...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Validando el directorio ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Protegiendo el directorio de datos de supervisión...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Cerrando la aplicación de la bandeja existente...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Deteniendo el servicio recopilador...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=Esperando a que se detenga el servicio recopilador...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Quitando el servicio recopilador anterior...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=Esperando a que termine de quitarse el servicio...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Aplicando tu elección sobre la configuración...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Aplicando tu elección sobre la base de datos...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 bytes
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Tamaño: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Recopilando desde: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Última actualización: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=Se encontró una base de datos de supervisión de una instalación anterior
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%nConservar los datos existentes sigue agregando datos a este historial, así que se mantienen tus tendencias, el historial de resistencia y el registro de alertas.%n%nEliminar los datos existentes empieza una base de datos nueva y vacía. El archivo existente se cambia de nombre con una marca de tiempo y se deja junto a la nueva para que puedas revisarlo o quitarlo tú mismo; el programa de instalación no borra tu historial.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=Esto reemplaza la base de datos de supervisión activa por una base de datos nueva y vacía. Tus tendencias, el historial de resistencia y el registro de alertas ya no aparecerán en la aplicación. La base de datos existente se cambia de nombre con una marca de tiempo y se deja junto a la nueva; el programa de instalación no la borra.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Se encontró la configuración de una instalación anterior
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Ya hay configuración del equipo, preferencias de la cuenta actual o credenciales de API.%n%nConservar los datos existentes reutiliza los valores guardados. La configuración que agrega esta versión usa sus nuevos valores predeterminados.%n%nEliminar los datos existentes empieza con la configuración predeterminada y quitará las credenciales de API guardadas. Esta elección no afecta a tu historial de supervisión.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=Esto elimina la configuración del equipo existente, las preferencias de la cuenta actual y las credenciales de API guardadas. El historial de supervisión no se elimina.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Eliminar los datos existentes
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Conservar los datos existentes
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%n¿Seguro que quieres continuar?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=Instalación de %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=Disk Activity Monitor debe cerrarse para que continúe la instalación
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=El programa de instalación detectó que el panel de la bandeja o el servicio recopilador están en ejecución. Deben detenerse antes de que se escriban los nuevos archivos de la aplicación.%n%nElige Cerrar automáticamente y continuar para que el programa de instalación los detenga ahora. O bien cierra la bandeja y detén tú mismo el servicio Disk Activity Monitor y, después, haz clic en Ya los cerré - continuar.
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Cerrar automáticamente y continuar
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=Ya los cerré - continuar
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor sigue en ejecución.%n%nCierra el panel de la bandeja y detén el servicio Disk Activity Monitor y, después, vuelve a hacer clic en Ya los cerré - continuar.

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=El programa de instalación se negó a reemplazar una base de datos a la que se accede mediante un punto de reanálisis:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=El programa de instalación no pudo cambiar el nombre de la base de datos existente:%n%1%n%nCierra todo lo que la esté usando (incluido el panel de la bandeja) y vuelve a ejecutar el programa de instalación.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=El programa de instalación se negó a usar Program Files porque es un punto de reanálisis.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=Por la seguridad del servicio, Disk Activity Monitor debe instalarse exactamente en:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=El programa de instalación se negó a usar un directorio de la aplicación, del servicio o de la bandeja que es un punto de reanálisis.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=El programa de instalación no pudo extraer su asistente de seguridad de directorios: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=El programa de instalación no pudo validar ni proteger este directorio sin seguir puntos de reanálisis:%n%1%nCódigo de salida del asistente de seguridad: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=El programa de instalación no pudo crear el directorio de la aplicación:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=El programa de instalación se negó a proteger un directorio de la aplicación que es un punto de reanálisis.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=El programa de instalación se negó a usar ProgramData porque es un punto de reanálisis.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=El programa de instalación se negó a usar el directorio de datos porque es un punto de reanálisis:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=El programa de instalación no pudo crear el directorio de datos:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=El programa de instalación se negó a proteger el directorio de datos porque se convirtió en un punto de reanálisis:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=El programa de instalación no puede usar el directorio de datos de Disk Activity Monitor porque es un punto de reanálisis.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=El programa de instalación no pudo inspeccionar ni detener de forma segura el proceso de la bandeja instalado. Código de salida de PowerShell: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=El programa de instalación no pudo inspeccionar los procesos de Disk Activity Monitor instalados.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=El programa de instalación no pudo inspeccionar los procesos de Disk Activity Monitor instalados. Código de salida de PowerShell: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=La instalación se canceló antes de cerrar la aplicación en ejecución.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=El programa de instalación se negó a eliminar un archivo de configuración que es un punto de reanálisis:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=El programa de instalación no pudo quitar el archivo de configuración. Cierra los programas que lo estén usando:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=El programa de instalación se negó a eliminar la configuración a través de un punto de reanálisis:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=El programa de instalación no pudo anular el registro del servicio "%1" existente.%nLa eliminación queda pendiente mientras algo mantenga abierto el servicio.%n%nCierra la consola Servicios (services.msc) y el Administrador de tareas y vuelve a ejecutar el programa de instalación.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=El programa de instalación terminó de copiar los archivos, pero el servicio "%1" no está registrado.%n%nLa recopilación no se ejecutará hasta que exista. Vuelve a ejecutar el programa de instalación o regístralo manualmente con:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=¿Quieres conservar la configuración de Disk Activity Monitor para una futura reinstalación?%n%nElige Sí para conservarla o No para eliminar la configuración del equipo, las preferencias y las credenciales de API guardadas de esta cuenta de Windows.%n%nTu historial de supervisión se conservará en este equipo en cualquier caso.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nPuedes quitar los archivos manualmente después de comprobar sus rutas.
