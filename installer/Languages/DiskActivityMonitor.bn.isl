; Disk Activity Monitor setup - Bengali (bn) custom messages, translated from DiskActivityMonitor.en.isl (the source of truth).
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
Task_AutoStart=সাইন ইন করার সময় ট্রে আইকন স্বয়ংক্রিয়ভাবে চালু করুন (সব ব্যবহারকারী)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=ড্যাশবোর্ডের জন্য একটি ডেস্কটপ শর্টকাট তৈরি করুন
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=ডেটা ফোল্ডার খুলুন
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Windows সার্ভিস নিবন্ধন করা হচ্ছে...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=সার্ভিস চালু করা হচ্ছে...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=ড্রাইভের সহনক্ষমতা রক্ষায় SSD/HDD-এর পড়া-লেখার প্রবণতা সংগ্রহ করে।
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=এখনই %1 চালু করুন

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Disk Activity Monitor প্রস্তুত করা হচ্ছে
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=সেটআপ ফোল্ডারগুলো সুরক্ষিত করছে এবং বিদ্যমান ইনস্টলেশন প্রতিস্থাপন করছে।

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=ইনস্টলেশনের গন্তব্য পরীক্ষা করা হচ্ছে...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=ইনস্টলেশনের গন্তব্য যাচাই করা হচ্ছে...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=অ্যাপ্লিকেশন ফোল্ডারগুলো পরীক্ষা করা হচ্ছে...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Program Files ডিরেক্টরি যাচাই করা হচ্ছে...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=অ্যাপ্লিকেশন ডিরেক্টরি সুরক্ষিত করা হচ্ছে...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=সার্ভিস ডিরেক্টরি সুরক্ষিত করা হচ্ছে...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=ট্রে ডিরেক্টরি সুরক্ষিত করা হচ্ছে...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=পর্যবেক্ষণ ডেটা ডিরেক্টরি পরীক্ষা করা হচ্ছে...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=ProgramData ডিরেক্টরি যাচাই করা হচ্ছে...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=পর্যবেক্ষণ ডেটা ডিরেক্টরি সুরক্ষিত করা হচ্ছে...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=বিদ্যমান ট্রে অ্যাপ্লিকেশন বন্ধ করা হচ্ছে...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=কালেক্টর সার্ভিস বন্ধ করা হচ্ছে...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=কালেক্টর সার্ভিস বন্ধ হওয়ার জন্য অপেক্ষা করা হচ্ছে...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=আগের কালেক্টর সার্ভিস সরানো হচ্ছে...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=সার্ভিস সরানো সম্পূর্ণ হওয়ার জন্য অপেক্ষা করা হচ্ছে...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=সেটিংস নিয়ে আপনার পছন্দ প্রয়োগ করা হচ্ছে...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=ডেটাবেস নিয়ে আপনার পছন্দ প্রয়োগ করা হচ্ছে...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 বাইট
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=আকার: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=সংগ্রহ শুরু: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=সর্বশেষ আপডেট: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=আগের ইনস্টলেশনের একটি পর্যবেক্ষণ ডেটাবেস পাওয়া গেছে
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%n"বিদ্যমান ডেটা রাখুন" বেছে নিলে এই ইতিহাসেই নতুন ডেটা যোগ হতে থাকে, তাই আপনার প্রবণতা, সহনক্ষমতার ইতিহাস ও অ্যালার্ট লগ বজায় থাকে।%n%n"বিদ্যমান ডেটা মুছুন" একটি নতুন, খালি ডেটাবেস শুরু করে। বিদ্যমান ফাইলটির নামের সঙ্গে টাইমস্ট্যাম্প যোগ করে সেটি পাশেই রাখা হয়, যাতে আপনি নিজে সেটি পরীক্ষা করতে বা সরাতে পারেন; সেটআপ আপনার ইতিহাস মুছে ফেলে না।
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=এটি সক্রিয় পর্যবেক্ষণ ডেটাবেসকে একটি নতুন, খালি ডেটাবেস দিয়ে প্রতিস্থাপন করে। আপনার প্রবণতা, সহনক্ষমতার ইতিহাস ও অ্যালার্ট লগ আর অ্যাপে দেখা যাবে না। বিদ্যমান ডেটাবেসের নামের সঙ্গে টাইমস্ট্যাম্প যোগ করে সেটি নতুনটির পাশে রাখা হয়; সেটআপ এটি মুছে ফেলে না।

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=আগের ইনস্টলেশনের সেটিংস পাওয়া গেছে
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=মেশিনের সেটিংস, বর্তমান অ্যাকাউন্টের পছন্দ বা API ক্রেডেনশিয়াল ইতিমধ্যে আছে।%n%n"বিদ্যমান ডেটা রাখুন" আপনার সংরক্ষিত মানগুলো আবার ব্যবহার করে। এই সংস্করণে যোগ হওয়া সেটিংস তাদের নতুন ডিফল্ট মান ব্যবহার করে।%n%n"বিদ্যমান ডেটা মুছুন" ডিফল্ট সেটিংস থেকে শুরু করে এবং সংরক্ষিত API ক্রেডেনশিয়াল সরিয়ে দেয়। এই পছন্দ আপনার পর্যবেক্ষণ ইতিহাসকে প্রভাবিত করে না।
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=এটি বিদ্যমান মেশিন সেটিংস, বর্তমান অ্যাকাউন্টের পছন্দ ও সংরক্ষিত API ক্রেডেনশিয়াল মুছে ফেলে। পর্যবেক্ষণ ইতিহাস মোছা হয় না।

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=বিদ্যমান ডেটা &মুছুন
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=বিদ্যমান ডেটা রাখুন
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nআপনি কি নিশ্চিতভাবে চালিয়ে যেতে চান?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=%1 সেটআপ
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=সেটআপ চালিয়ে যাওয়ার আগে Disk Activity Monitor বন্ধ করতে হবে
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=সেটআপ দেখেছে যে ট্রে ড্যাশবোর্ড বা কালেক্টর সার্ভিস চলছে। সেটআপ নতুন অ্যাপ্লিকেশন ফাইল লেখার আগে এগুলো বন্ধ করতে হবে।%n%nসেটআপকে এখনই এগুলো বন্ধ করতে দিতে "স্বয়ংক্রিয়ভাবে বন্ধ করে চালিয়ে যান" বেছে নিন। অথবা নিজে ট্রে বন্ধ করুন ও Disk Activity Monitor সার্ভিস থামান, তারপর "আমি বন্ধ করেছি - চালিয়ে যান" ক্লিক করুন।
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=স্বয়ংক্রিয়ভাবে বন্ধ করে চালিয়ে যান
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=আমি বন্ধ করেছি - চালিয়ে যান
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor এখনও চলছে।%n%nট্রে ড্যাশবোর্ড বন্ধ করুন এবং Disk Activity Monitor সার্ভিস থামান, তারপর আবার "আমি বন্ধ করেছি - চালিয়ে যান" ক্লিক করুন।

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=রিপার্স পয়েন্টের মাধ্যমে পৌঁছানো একটি ডেটাবেস প্রতিস্থাপন করতে সেটআপ অস্বীকার করেছে:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=সেটআপ বিদ্যমান ডেটাবেসের নাম পরিবর্তন করতে পারেনি:%n%1%n%nএটি ব্যবহার করছে এমন সবকিছু (ট্রে ড্যাশবোর্ডসহ) বন্ধ করুন এবং আবার সেটআপ চালান।
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Program Files একটি রিপার্স পয়েন্ট হওয়ায় সেটআপ এটি ব্যবহার করতে অস্বীকার করেছে।
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=সার্ভিসের নিরাপত্তার জন্য Disk Activity Monitor অবশ্যই ঠিক এই অবস্থানে ইনস্টল করতে হবে:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=রিপার্স পয়েন্ট এমন কোনো অ্যাপ্লিকেশন, সার্ভিস বা ট্রে ডিরেক্টরি ব্যবহার করতে সেটআপ অস্বীকার করেছে।
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=সেটআপ তার ডিরেক্টরি নিরাপত্তা সহায়ক বের করতে পারেনি: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=রিপার্স পয়েন্ট অনুসরণ না করে সেটআপ এই ডিরেক্টরি যাচাই বা সুরক্ষিত করতে পারেনি:%n%1%nনিরাপত্তা সহায়কের এক্সিট কোড: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=সেটআপ অ্যাপ্লিকেশন ডিরেক্টরি তৈরি করতে পারেনি:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=রিপার্স পয়েন্ট এমন একটি অ্যাপ্লিকেশন ডিরেক্টরি সুরক্ষিত করতে সেটআপ অস্বীকার করেছে।
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=ProgramData একটি রিপার্স পয়েন্ট হওয়ায় সেটআপ এটি ব্যবহার করতে অস্বীকার করেছে।
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=ডেটা ডিরেক্টরিটি একটি রিপার্স পয়েন্ট হওয়ায় সেটআপ এটি ব্যবহার করতে অস্বীকার করেছে:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=সেটআপ ডেটা ডিরেক্টরি তৈরি করতে পারেনি:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=ডেটা ডিরেক্টরিটি একটি রিপার্স পয়েন্টে পরিণত হওয়ায় সেটআপ এটি সুরক্ষিত করতে অস্বীকার করেছে:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Disk Activity Monitor-এর ডেটা ডিরেক্টরিটি একটি রিপার্স পয়েন্ট হওয়ায় সেটআপ এটি ব্যবহার করতে পারছে না।%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=সেটআপ ইনস্টল করা ট্রে প্রসেস নিরাপদে পরীক্ষা বা বন্ধ করতে পারেনি। PowerShell এক্সিট কোড: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=সেটআপ ইনস্টল করা Disk Activity Monitor প্রসেসগুলো পরীক্ষা করতে পারেনি।
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=সেটআপ ইনস্টল করা Disk Activity Monitor প্রসেসগুলো পরীক্ষা করতে পারেনি। PowerShell এক্সিট কোড: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=চলমান অ্যাপ্লিকেশন বন্ধ হওয়ার আগেই সেটআপ বাতিল করা হয়েছে।
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=রিপার্স পয়েন্ট এমন একটি সেটিংস ফাইল মুছতে সেটআপ অস্বীকার করেছে:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=সেটআপ সেটিংস ফাইলটি সরাতে পারেনি। এটি ব্যবহার করছে এমন সব প্রোগ্রাম বন্ধ করুন:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=রিপার্স পয়েন্টের মাধ্যমে সেটিংস মুছতে সেটআপ অস্বীকার করেছে:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=সেটআপ বিদ্যমান "%1" সার্ভিসের নিবন্ধন বাতিল করতে পারেনি।%nকোনো কিছু সার্ভিসটি খুলে রাখলে মুছে ফেলার কাজ অপেক্ষমাণ থাকে।%n%nসার্ভিস কনসোল (services.msc) ও টাস্ক ম্যানেজার বন্ধ করুন, তারপর আবার সেটআপ চালান।
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=সেটআপ ফাইল কপি করা শেষ করেছে, কিন্তু "%1" সার্ভিসটি নিবন্ধিত নয়।%n%nএটি না থাকা পর্যন্ত সংগ্রহ চলবে না। আবার সেটআপ চালান, অথবা এই কমান্ড দিয়ে নিজে নিবন্ধন করুন:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=ভবিষ্যতে আবার ইনস্টল করার জন্য আপনি কি আপনার Disk Activity Monitor সেটিংস রাখতে চান?%n%nরাখতে "হ্যাঁ" বেছে নিন, অথবা এই Windows অ্যাকাউন্টের মেশিন সেটিংস, পছন্দ ও সংরক্ষিত API ক্রেডেনশিয়াল মুছতে "না" বেছে নিন।%n%nযেকোনো ক্ষেত্রেই আপনার পর্যবেক্ষণ ইতিহাস এই কম্পিউটারে থেকে যাবে।
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nপাথগুলো পরীক্ষা করে আপনি ফাইলগুলো নিজে সরাতে পারেন।
