; Disk Activity Monitor setup - Chinese (Simplified) (zh-Hans) custom messages, translated from DiskActivityMonitor.en.isl.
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
Task_AutoStart=登录时自动启动托盘图标（所有用户）
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=为仪表板创建桌面快捷方式
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=打开数据文件夹
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=正在注册 Windows 服务...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=正在启动服务...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=收集 SSD/HDD 读写趋势，保护驱动器耐久度。
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=立即启动 %1

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=正在准备 Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=安装程序正在保护文件夹并替换现有安装。

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=正在检查安装目标...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=正在验证安装目标...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=正在检查应用程序文件夹...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=正在验证 Program Files 目录...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=正在保护应用程序目录...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=正在保护服务目录...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=正在保护托盘目录...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=正在检查监视数据目录...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=正在验证 ProgramData 目录...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=正在保护监视数据目录...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=正在关闭现有的托盘应用程序...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=正在停止收集器服务...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=正在等待收集器服务停止...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=正在删除以前的收集器服务...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=正在等待服务删除完成...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=正在应用你对设置的选择...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=正在应用你对数据库的选择...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 字节
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=大小：%1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=开始收集时间：%1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=上次更新时间：%1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=找到以前安装留下的监视数据库
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%n“保留现有数据”会继续在此历史记录中添加数据，因此你的趋势、耐久度历史记录和警报日志都会保留。%n%n“删除现有数据”会启动一个新的空数据库。现有文件会在原位置旁边以时间戳重命名，以便你自行查看或删除；安装程序不会清除你的历史记录。
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=此操作会用一个新的空数据库替换当前使用的监视数据库。你的趋势、耐久度历史记录和警报日志将不再显示在应用中。现有数据库会在新数据库旁边以时间戳重命名；安装程序不会清除它。

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=找到以前安装留下的设置
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=已存在计算机设置、当前帐户首选项或 API 凭据。%n%n“保留现有数据”会重复使用你保存的值。此版本新增的设置将使用新的默认值。%n%n“删除现有数据”会从默认设置开始，并删除已保存的 API 凭据。此选择不会影响你的监视历史记录。
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=此操作会删除现有的计算机设置、当前帐户首选项和已保存的 API 凭据。不会删除监视历史记录。

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=删除现有数据(&D)
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=保留现有数据
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%n确定要继续吗？

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=%1 安装程序
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=必须先关闭 Disk Activity Monitor，安装程序才能继续
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=安装程序检测到托盘仪表板或收集器服务正在运行。必须先停止它们，安装程序才能写入新的应用程序文件。%n%n选择“自动关闭并继续”，让安装程序立即停止它们。或者自行关闭托盘并停止 Disk Activity Monitor 服务，然后单击“我已关闭 - 继续”。
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=自动关闭并继续
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=我已关闭 - 继续
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor 仍在运行。%n%n请关闭托盘仪表板并停止 Disk Activity Monitor 服务，然后再次单击“我已关闭 - 继续”。

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=安装程序拒绝替换通过重分析点访问的数据库：%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=安装程序无法重命名现有数据库：%n%1%n%n请关闭正在使用它的所有程序（包括托盘仪表板），然后重新运行安装程序。
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Program Files 是一个重分析点，因此安装程序拒绝使用它。
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=出于服务安全考虑，Disk Activity Monitor 必须完全安装在以下位置：%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=安装程序拒绝使用属于重分析点的应用程序目录、服务目录或托盘目录。
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=安装程序无法解压缩其目录安全帮助程序：%1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=安装程序无法在不跟随重分析点的情况下验证或保护此目录：%n%1%n安全帮助程序退出代码：%2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=安装程序无法创建应用程序目录：%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=安装程序拒绝保护属于重分析点的应用程序目录。
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=ProgramData 是一个重分析点，因此安装程序拒绝使用它。
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=数据目录是一个重分析点，因此安装程序拒绝使用它：%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=安装程序无法创建数据目录：%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=数据目录已变为重分析点，因此安装程序拒绝保护它：%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Disk Activity Monitor 数据目录是一个重分析点，因此安装程序无法使用它。%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=安装程序无法安全地检查或停止已安装的托盘进程。PowerShell 退出代码：%1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=安装程序无法检查已安装的 Disk Activity Monitor 进程。
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=安装程序无法检查已安装的 Disk Activity Monitor 进程。PowerShell 退出代码：%1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=在关闭正在运行的应用程序之前，安装已取消。
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=安装程序拒绝删除属于重分析点的设置文件：%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=安装程序无法删除设置文件。请关闭正在使用它的所有程序：%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=安装程序拒绝通过重分析点删除设置：%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=安装程序无法注销现有的“%1”服务。%n只要仍有程序打开该服务，删除操作就会保持挂起状态。%n%n请关闭“服务”控制台（services.msc）和任务管理器，然后重新运行安装程序。
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=安装程序已完成文件复制，但“%1”服务未注册。%n%n在该服务存在之前，不会进行数据收集。请重新运行安装程序，或使用以下命令手动注册：%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=是否要保留 Disk Activity Monitor 设置，以便将来重新安装时使用？%n%n选择“是”可保留设置；选择“否”将删除此 Windows 帐户的计算机设置、首选项和已保存的 API 凭据。%n%n无论选择哪一项，你的监视历史记录都会保留在这台电脑上。
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%n检查文件路径后，你可以手动删除这些文件。
