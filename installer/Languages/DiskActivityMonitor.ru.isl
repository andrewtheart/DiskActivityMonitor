; Disk Activity Monitor setup - Russian custom messages, translated from DiskActivityMonitor.en.isl
; (the English file is the source of truth).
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
Task_AutoStart=Автоматически запускать значок в области уведомлений при входе в систему (для всех пользователей)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Создать ярлык панели мониторинга на рабочем столе
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Открыть папку данных
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Регистрация службы Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Запуск службы...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Собирает статистику чтения и записи SSD/HDD для сохранения ресурса дисков.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Запустить %1

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Подготовка Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=Программа установки защищает папки и заменяет существующую установку.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Проверка места установки...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Проверка допустимости места установки...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Проверка папок приложения...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Проверка каталога Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Защита каталога приложения...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Защита каталога службы...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Защита каталога приложения в области уведомлений...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Проверка каталога данных мониторинга...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Проверка каталога ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Защита каталога данных мониторинга...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Закрытие запущенного приложения в области уведомлений...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Остановка службы сборщика...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=Ожидание остановки службы сборщика...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Удаление предыдущей службы сборщика...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=Ожидание завершения удаления службы...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Применение выбранного варианта для параметров...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Применение выбранного варианта для базы данных...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 B
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Размер: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Сбор данных с: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Последнее обновление: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=Найдена база данных мониторинга от предыдущей установки
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%n«Сохранить существующие данные» — история продолжит пополняться, а динамика записи, история ресурса и журнал оповещений сохранятся.%n%n«Удалить существующие данные» — будет создана новая пустая база данных. Существующий файл переименовывается с добавлением отметки времени и остаётся рядом, чтобы вы могли просмотреть или удалить его сами; программа установки не стирает вашу историю.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=Активная база данных мониторинга будет заменена новой пустой базой данных. Динамика записи, история ресурса и журнал оповещений больше не будут отображаться в приложении. Существующая база данных переименовывается с добавлением отметки времени и остаётся рядом с новой; программа установки её не стирает.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Найдены параметры от предыдущей установки
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Уже существуют параметры компьютера, настройки текущей учётной записи или учётные данные API.%n%n«Сохранить существующие данные» — будут использованы сохранённые значения. Параметры, добавленные в этой версии, получат новые значения по умолчанию.%n%n«Удалить существующие данные» — будут использованы параметры по умолчанию, а сохранённые учётные данные API будут удалены. Этот выбор не влияет на историю мониторинга.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=Существующие параметры компьютера, настройки текущей учётной записи и сохранённые учётные данные API будут удалены. История мониторинга не удаляется.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Удалить существующие данные
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Сохранить существующие данные
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nВы действительно хотите продолжить?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=Установка %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=Чтобы продолжить установку, необходимо закрыть Disk Activity Monitor
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=Программа установки обнаружила, что работает панель мониторинга в области уведомлений или служба сборщика. Их необходимо остановить до записи новых файлов приложения.%n%nНажмите «Закрыть и продолжить», чтобы программа установки остановила их сейчас. Или закройте приложение в области уведомлений и остановите службу Disk Activity Monitor самостоятельно, затем нажмите «Закрыто — продолжить».
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Закрыть и продолжить
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=Закрыто — продолжить
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor всё ещё работает.%n%nЗакройте панель мониторинга в области уведомлений и остановите службу Disk Activity Monitor, затем снова нажмите «Закрыто — продолжить».

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=Программа установки отказалась заменять базу данных, доступ к которой идёт через точку повторного анализа:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=Программе установки не удалось переименовать существующую базу данных:%n%1%n%nЗакройте все программы, которые её используют (включая панель мониторинга в области уведомлений), и снова запустите установку.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Программа установки отказалась использовать Program Files, так как это точка повторного анализа.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=В целях безопасности службы Disk Activity Monitor необходимо установить строго в эту папку:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=Программа установки отказалась использовать каталог приложения, службы или области уведомлений, являющийся точкой повторного анализа.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=Программе установки не удалось извлечь вспомогательное средство защиты каталогов: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=Программе установки не удалось проверить или защитить этот каталог без перехода по точкам повторного анализа:%n%1%nКод выхода вспомогательного средства защиты: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=Программе установки не удалось создать каталог приложения:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=Программа установки отказалась защищать каталог приложения, являющийся точкой повторного анализа.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=Программа установки отказалась использовать ProgramData, так как это точка повторного анализа.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=Программа установки отказалась использовать каталог данных, так как это точка повторного анализа:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=Программе установки не удалось создать каталог данных:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=Программа установки отказалась защищать каталог данных, так как он стал точкой повторного анализа:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Программа установки не может использовать каталог данных Disk Activity Monitor, так как это точка повторного анализа.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=Программе установки не удалось безопасно проверить или остановить установленный процесс в области уведомлений. Код выхода PowerShell: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=Программе установки не удалось проверить установленные процессы Disk Activity Monitor.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=Программе установки не удалось проверить установленные процессы Disk Activity Monitor. Код выхода PowerShell: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=Установка отменена до закрытия работающего приложения.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=Программа установки отказалась удалять файл параметров, являющийся точкой повторного анализа:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=Программе установки не удалось удалить файл параметров. Закройте все программы, которые его используют:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=Программа установки отказалась удалять параметры через точку повторного анализа:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=Программе установки не удалось отменить регистрацию существующей службы «%1».%nУдаление остаётся отложенным, пока что-либо удерживает службу открытой.%n%nЗакройте консоль «Службы» (services.msc) и диспетчер задач, затем снова запустите установку.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=Программа установки скопировала файлы, но служба «%1» не зарегистрирована.%n%nСбор данных не будет работать, пока служба не появится. Снова запустите установку или зарегистрируйте службу вручную командой:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=Сохранить параметры Disk Activity Monitor для будущей переустановки?%n%nНажмите «Да», чтобы сохранить их, или «Нет», чтобы удалить параметры компьютера, настройки и сохранённые учётные данные API для этой учётной записи Windows.%n%nИстория мониторинга в любом случае останется на этом компьютере.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nВы можете удалить файлы вручную, проверив их пути.
