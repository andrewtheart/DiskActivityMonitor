; Disk Activity Monitor setup - Hindi (hi) custom messages, translated from DiskActivityMonitor.en.isl (the source of truth).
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
Task_AutoStart=साइन इन करने पर ट्रे आइकन स्वचालित रूप से शुरू करें (सभी उपयोगकर्ता)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=डैशबोर्ड के लिए डेस्कटॉप शॉर्टकट बनाएँ
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=डेटा फ़ोल्डर खोलें
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Windows सेवा पंजीकृत की जा रही है...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=सेवा शुरू की जा रही है...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=ड्राइव की सहनशक्ति की सुरक्षा के लिए SSD/HDD के पठन-लेखन रुझान एकत्र करती है।
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=%1 अभी लॉन्च करें

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Disk Activity Monitor तैयार किया जा रहा है
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=सेटअप फ़ोल्डरों को सुरक्षित कर रहा है और मौजूदा इंस्टॉलेशन को बदल रहा है।

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=इंस्टॉलेशन लक्ष्य की जाँच की जा रही है...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=इंस्टॉलेशन लक्ष्य को सत्यापित किया जा रहा है...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=ऐप्लिकेशन फ़ोल्डरों की जाँच की जा रही है...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Program Files फ़ोल्डर को सत्यापित किया जा रहा है...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=ऐप्लिकेशन फ़ोल्डर को सुरक्षित किया जा रहा है...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=सेवा फ़ोल्डर को सुरक्षित किया जा रहा है...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=ट्रे फ़ोल्डर को सुरक्षित किया जा रहा है...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=निगरानी डेटा फ़ोल्डर की जाँच की जा रही है...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=ProgramData फ़ोल्डर को सत्यापित किया जा रहा है...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=निगरानी डेटा फ़ोल्डर को सुरक्षित किया जा रहा है...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=मौजूदा ट्रे ऐप को बंद किया जा रहा है...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=कलेक्टर सेवा को रोका जा रहा है...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=कलेक्टर सेवा के रुकने की प्रतीक्षा की जा रही है...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=पिछली कलेक्टर सेवा को निकाला जा रहा है...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=सेवा को निकालने की प्रक्रिया पूरी होने की प्रतीक्षा की जा रही है...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=सेटिंग्स के लिए आपका चुनाव लागू किया जा रहा है...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=डेटाबेस के लिए आपका चुनाव लागू किया जा रहा है...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 बाइट
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=आकार: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=संग्रह की शुरुआत: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=अंतिम अपडेट: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=पिछले इंस्टॉलेशन का एक निगरानी डेटाबेस मिला है
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%n"मौजूदा डेटा रखें" चुनने पर इसी इतिहास में डेटा जुड़ता रहेगा, ताकि आपके रुझान, सहनशक्ति इतिहास और अलर्ट लॉग बरकरार रहें।%n%n"मौजूदा डेटा हटाएँ" चुनने पर एक नया, खाली डेटाबेस शुरू होगा। मौजूदा फ़ाइल का नाम टाइमस्टैम्प के साथ बदल दिया जाता है और वह उसी फ़ोल्डर में रहती है, ताकि आप उसे स्वयं देख या हटा सकें; सेटअप आपका इतिहास नहीं मिटाता।
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=यह सक्रिय निगरानी डेटाबेस को एक नए, खाली डेटाबेस से बदल देता है। आपके रुझान, सहनशक्ति इतिहास और अलर्ट लॉग अब ऐप में नहीं दिखेंगे। मौजूदा डेटाबेस का नाम टाइमस्टैम्प के साथ बदल दिया जाता है और वह नए डेटाबेस के पास ही रहता है; सेटअप उसे नहीं मिटाता।

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=पिछले इंस्टॉलेशन की सेटिंग्स मिली हैं
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=मशीन सेटिंग्स, वर्तमान खाते की प्राथमिकताएँ या API क्रेडेंशियल पहले से मौजूद हैं।%n%n"मौजूदा डेटा रखें" चुनने पर आपके सहेजे गए मानों का फिर से उपयोग किया जाता है। इस संस्करण में जोड़ी गई सेटिंग्स अपने नए डिफ़ॉल्ट मानों का उपयोग करती हैं।%n%n"मौजूदा डेटा हटाएँ" चुनने पर डिफ़ॉल्ट सेटिंग्स से शुरुआत होगी और सहेजे गए API क्रेडेंशियल निकाल दिए जाएँगे। इस चुनाव से आपका निगरानी इतिहास प्रभावित नहीं होता।
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=यह मौजूदा मशीन सेटिंग्स, वर्तमान खाते की प्राथमिकताएँ और सहेजे गए API क्रेडेंशियल हटा देता है। निगरानी इतिहास नहीं हटाया जाता।

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=मौजूदा डेटा &हटाएँ
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=मौजूदा डेटा रखें
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nक्या आप वाकई जारी रखना चाहते हैं?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=%1 सेटअप
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=सेटअप जारी रहने से पहले Disk Activity Monitor का बंद होना ज़रूरी है
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=सेटअप ने पाया कि ट्रे डैशबोर्ड या कलेक्टर सेवा चल रही है। सेटअप द्वारा नई ऐप्लिकेशन फ़ाइलें लिखे जाने से पहले इन्हें रोकना ज़रूरी है।%n%nसेटअप से इन्हें अभी रुकवाने के लिए "स्वतः बंद करें और जारी रखें" चुनें। या ट्रे बंद करें और Disk Activity Monitor सेवा को स्वयं रोकें, फिर "मैंने बंद कर दिया - जारी रखें" पर क्लिक करें।
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=स्वतः बंद करें और जारी रखें
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=मैंने बंद कर दिया - जारी रखें
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor अभी भी चल रहा है।%n%nट्रे डैशबोर्ड बंद करें और Disk Activity Monitor सेवा को रोकें, फिर "मैंने बंद कर दिया - जारी रखें" पर दोबारा क्लिक करें।

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=सेटअप ने ऐसे डेटाबेस को बदलने से इनकार किया जिस तक रीपार्स पॉइंट के माध्यम से पहुँचा गया था:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=सेटअप मौजूदा डेटाबेस का नाम नहीं बदल सका:%n%1%n%nइसका उपयोग करने वाली हर चीज़ (ट्रे डैशबोर्ड सहित) बंद करें और सेटअप फिर से चलाएँ।
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=सेटअप ने Program Files का उपयोग करने से इनकार किया क्योंकि यह एक रीपार्स पॉइंट है।
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=सेवा की सुरक्षा के लिए, Disk Activity Monitor को ठीक इसी स्थान पर इंस्टॉल किया जाना चाहिए:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=सेटअप ने ऐसे ऐप्लिकेशन, सेवा या ट्रे फ़ोल्डर का उपयोग करने से इनकार किया जो रीपार्स पॉइंट है।
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=सेटअप अपना फ़ोल्डर सुरक्षा सहायक एक्सट्रैक्ट नहीं कर सका: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=सेटअप रीपार्स पॉइंट का अनुसरण किए बिना इस फ़ोल्डर को सत्यापित या सुरक्षित नहीं कर सका:%n%1%nसुरक्षा सहायक का निकास कोड: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=सेटअप ऐप्लिकेशन फ़ोल्डर नहीं बना सका:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=सेटअप ने ऐसे ऐप्लिकेशन फ़ोल्डर को सुरक्षित करने से इनकार किया जो रीपार्स पॉइंट है।
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=सेटअप ने ProgramData का उपयोग करने से इनकार किया क्योंकि यह एक रीपार्स पॉइंट है।
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=सेटअप ने डेटा फ़ोल्डर का उपयोग करने से इनकार किया क्योंकि यह एक रीपार्स पॉइंट है:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=सेटअप डेटा फ़ोल्डर नहीं बना सका:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=सेटअप ने डेटा फ़ोल्डर को सुरक्षित करने से इनकार किया क्योंकि वह रीपार्स पॉइंट बन गया:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=सेटअप Disk Activity Monitor डेटा फ़ोल्डर का उपयोग नहीं कर सकता क्योंकि यह एक रीपार्स पॉइंट है।%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=सेटअप इंस्टॉल किए गए ट्रे प्रोसेस की सुरक्षित रूप से जाँच नहीं कर सका या उसे रोक नहीं सका। PowerShell निकास कोड: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=सेटअप इंस्टॉल किए गए Disk Activity Monitor प्रोसेस की जाँच नहीं कर सका।
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=सेटअप इंस्टॉल किए गए Disk Activity Monitor प्रोसेस की जाँच नहीं कर सका। PowerShell निकास कोड: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=चल रहे ऐप्लिकेशन के बंद होने से पहले ही सेटअप रद्द कर दिया गया।
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=सेटअप ने ऐसी सेटिंग्स फ़ाइल को हटाने से इनकार किया जो रीपार्स पॉइंट है:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=सेटअप सेटिंग्स फ़ाइल को नहीं निकाल सका। इसका उपयोग करने वाले सभी प्रोग्राम बंद करें:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=सेटअप ने रीपार्स पॉइंट के माध्यम से सेटिंग्स हटाने से इनकार किया:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=सेटअप मौजूदा "%1" सेवा का पंजीकरण रद्द नहीं कर सका।%nजब तक कोई चीज़ सेवा को खुला रखे हुए है, तब तक उसका हटाया जाना लंबित रहता है।%n%nसेवाएँ कंसोल (services.msc) और कार्य प्रबंधक बंद करें, फिर सेटअप दोबारा चलाएँ।
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=सेटअप ने फ़ाइलें कॉपी कर दी हैं, लेकिन "%1" सेवा पंजीकृत नहीं है।%n%nजब तक यह सेवा मौजूद नहीं होगी, तब तक डेटा संग्रह नहीं चलेगा। सेटअप फिर से चलाएँ, या इस कमांड से इसे मैन्युअल रूप से पंजीकृत करें:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=क्या आप भविष्य में दोबारा इंस्टॉल करने के लिए अपनी Disk Activity Monitor सेटिंग्स रखना चाहते हैं?%n%nउन्हें रखने के लिए "हाँ" चुनें, या इस Windows खाते की मशीन सेटिंग्स, प्राथमिकताएँ और सहेजे गए API क्रेडेंशियल हटाने के लिए "नहीं" चुनें।%n%nदोनों ही स्थितियों में आपका निगरानी इतिहास इस कंप्यूटर पर बना रहेगा।
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nउनके पथ जाँचने के बाद आप फ़ाइलों को मैन्युअल रूप से निकाल सकते हैं।
