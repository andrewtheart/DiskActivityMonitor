; Disk Activity Monitor setup - Arabic (ar) custom messages, translated from DiskActivityMonitor.en.isl (the source of truth).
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
Task_AutoStart=بدء تشغيل أيقونة علبة النظام تلقائيًا عند تسجيل الدخول (لكل المستخدمين)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=إنشاء اختصار على سطح المكتب للوحة المعلومات
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=فتح مجلد البيانات
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=جارٍ تسجيل خدمة Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=جارٍ بدء الخدمة...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=تجمع اتجاهات القراءة والكتابة على SSD/HDD لحماية قدرة تحمل محركات الأقراص.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=تشغيل %1 الآن

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=جارٍ تحضير Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=يقوم برنامج الإعداد بتأمين المجلدات واستبدال التثبيت الحالي.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=جارٍ التحقق من وجهة التثبيت...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=جارٍ التحقق من صحة وجهة التثبيت...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=جارٍ التحقق من مجلدات التطبيق...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=جارٍ التحقق من صحة المجلد Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=جارٍ تأمين مجلد التطبيق...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=جارٍ تأمين مجلد الخدمة...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=جارٍ تأمين مجلد تطبيق علبة النظام...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=جارٍ التحقق من مجلد بيانات المراقبة...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=جارٍ التحقق من صحة المجلد ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=جارٍ تأمين مجلد بيانات المراقبة...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=جارٍ إغلاق تطبيق علبة النظام الحالي...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=جارٍ إيقاف خدمة المُجمِّع...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=جارٍ انتظار توقف خدمة المُجمِّع...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=جارٍ إزالة خدمة المُجمِّع السابقة...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=جارٍ انتظار اكتمال إزالة الخدمة...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=جارٍ تطبيق اختيارك بشأن الإعدادات...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=جارٍ تطبيق اختيارك بشأن قاعدة البيانات...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 بايت
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=الحجم: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=الجمع منذ: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=آخر تحديث: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=تم العثور على قاعدة بيانات مراقبة من تثبيت سابق
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%nيؤدي "الاحتفاظ بالبيانات الموجودة" إلى مواصلة الإضافة إلى هذا السجل، فتنتقل الاتجاهات وسجل قدرة التحمل وسجل التنبيهات.%n%nيبدأ "حذف البيانات الموجودة" قاعدة بيانات جديدة فارغة. تتم إعادة تسمية الملف الحالي بإضافة طابع زمني ويبقى بجوارها حتى تتمكن من فحصه أو إزالته بنفسك؛ ولا يمحو برنامج الإعداد السجل.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=يؤدي هذا إلى استبدال قاعدة بيانات المراقبة النشطة بقاعدة بيانات جديدة فارغة. لن تظهر الاتجاهات وسجل قدرة التحمل وسجل التنبيهات في التطبيق بعد الآن. تتم إعادة تسمية قاعدة البيانات الحالية بإضافة طابع زمني وتبقى بجوار الجديدة؛ ولا يمحوها برنامج الإعداد.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=تم العثور على إعدادات من تثبيت سابق
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=توجد بالفعل إعدادات للجهاز، أو تفضيلات للحساب الحالي، أو بيانات اعتماد API.%n%nيعيد "الاحتفاظ بالبيانات الموجودة" استخدام القيم المحفوظة. وتستخدم الإعدادات التي أضافها هذا الإصدار قيمها الافتراضية الجديدة.%n%nيبدأ "حذف البيانات الموجودة" بالإعدادات الافتراضية وسيزيل بيانات اعتماد API المحفوظة. لا يتأثر سجل المراقبة بهذا الاختيار.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=يؤدي هذا إلى حذف إعدادات الجهاز الحالية، وتفضيلات الحساب الحالي، وبيانات اعتماد API المحفوظة. لا يتم حذف سجل المراقبة.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&حذف البيانات الموجودة
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=الاحتفاظ بالبيانات الموجودة
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nهل تريد بالتأكيد المتابعة؟

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=إعداد %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=يجب إغلاق Disk Activity Monitor قبل متابعة الإعداد
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=اكتشف برنامج الإعداد أن لوحة المعلومات في علبة النظام أو خدمة المُجمِّع قيد التشغيل. يجب إيقافهما قبل أن يكتب برنامج الإعداد ملفات التطبيق الجديدة.%n%nاختر "إغلاق تلقائي ومتابعة" ليوقفهما برنامج الإعداد الآن. أو أغلق تطبيق علبة النظام وأوقف خدمة Disk Activity Monitor بنفسك، ثم انقر "أغلقتهما - متابعة".
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=إغلاق تلقائي ومتابعة
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=أغلقتهما - متابعة
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=لا يزال Disk Activity Monitor قيد التشغيل.%n%nأغلق لوحة المعلومات في علبة النظام وأوقف خدمة Disk Activity Monitor، ثم انقر "أغلقتهما - متابعة" مرة أخرى.

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=رفض برنامج الإعداد استبدال قاعدة بيانات يتم الوصول إليها عبر نقطة إعادة تحليل:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=تعذّر على برنامج الإعداد إعادة تسمية قاعدة البيانات الحالية:%n%1%n%nأغلق أي برنامج يستخدمها (بما في ذلك لوحة المعلومات في علبة النظام) وشغّل برنامج الإعداد مرة أخرى.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=رفض برنامج الإعداد استخدام Program Files لأنه نقطة إعادة تحليل.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=لأمان الخدمة، يجب تثبيت Disk Activity Monitor في هذا الموقع بالضبط:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=رفض برنامج الإعداد استخدام مجلد تطبيق أو خدمة أو علبة نظام يمثل نقطة إعادة تحليل.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=تعذّر على برنامج الإعداد استخراج الأداة المساعدة لأمان المجلدات: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=تعذّر على برنامج الإعداد التحقق من صحة هذا المجلد أو تأمينه دون اتباع نقاط إعادة التحليل:%n%1%nرمز خروج الأداة المساعدة للأمان: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=تعذّر على برنامج الإعداد إنشاء مجلد التطبيق:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=رفض برنامج الإعداد تأمين مجلد تطبيق يمثل نقطة إعادة تحليل.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=رفض برنامج الإعداد استخدام ProgramData لأنه نقطة إعادة تحليل.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=رفض برنامج الإعداد استخدام مجلد البيانات لأنه نقطة إعادة تحليل:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=تعذّر على برنامج الإعداد إنشاء مجلد البيانات:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=رفض برنامج الإعداد تأمين مجلد البيانات لأنه أصبح نقطة إعادة تحليل:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=لا يمكن لبرنامج الإعداد استخدام مجلد بيانات Disk Activity Monitor لأنه نقطة إعادة تحليل.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=تعذّر على برنامج الإعداد فحص عملية علبة النظام المثبتة أو إيقافها بأمان. رمز خروج PowerShell: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=تعذّر على برنامج الإعداد فحص عمليات Disk Activity Monitor المثبتة.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=تعذّر على برنامج الإعداد فحص عمليات Disk Activity Monitor المثبتة. رمز خروج PowerShell: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=تم إلغاء الإعداد قبل إغلاق التطبيق قيد التشغيل.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=رفض برنامج الإعداد حذف ملف إعدادات يمثل نقطة إعادة تحليل:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=تعذّر على برنامج الإعداد إزالة ملف الإعدادات. أغلق أي برامج تستخدمه:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=رفض برنامج الإعداد حذف الإعدادات عبر نقطة إعادة تحليل:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=تعذّر على برنامج الإعداد إلغاء تسجيل الخدمة "%1" الحالية.%nيظل الحذف معلقًا ما دام هناك شيء يُبقي الخدمة مفتوحة.%n%nأغلق وحدة تحكم الخدمات (services.msc) وإدارة المهام، ثم شغّل برنامج الإعداد مرة أخرى.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=انتهى برنامج الإعداد من نسخ الملفات، لكن الخدمة "%1" غير مسجلة.%n%nلن يعمل الجمع حتى تكون موجودة. شغّل برنامج الإعداد مرة أخرى، أو سجّلها يدويًا باستخدام:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=هل تريد الاحتفاظ بإعدادات Disk Activity Monitor لإعادة تثبيت مستقبلية؟%n%nاختر "نعم" للاحتفاظ بها، أو "لا" لحذف إعدادات الجهاز والتفضيلات وبيانات اعتماد API المحفوظة لحساب Windows هذا.%n%nسيبقى سجل المراقبة على هذا الكمبيوتر في كلتا الحالتين.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nيمكنك إزالة الملفات يدويًا بعد التحقق من مساراتها.
