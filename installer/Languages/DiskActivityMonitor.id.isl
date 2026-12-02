; Disk Activity Monitor setup - Indonesian (id) custom messages, translated from DiskActivityMonitor.en.isl.
;
; DiskActivityMonitor.en.isl is the source of truth: keep the same keys, placeholders (%1, %2 ...),
; line breaks (%n) and '&' accelerators. The comment above each key describes it (in English).
; Save as UTF-8 WITH a byte order mark (BOM).
; Inno Setup's own wizard texts come from Indonesian.isl, not from here.

[CustomMessages]

; [Tasks] checkbox on the "Select Additional Tasks" wizard page.
Task_AutoStart=Mulai ikon baki secara otomatis saat masuk (semua pengguna)
; [Tasks] checkbox on the "Select Additional Tasks" wizard page (unchecked by default).
Task_DesktopIcon=Buat pintasan desktop untuk dasbor
; Start menu shortcut name that opens the monitoring data folder. Used as a file name: do not use \ / : * ? " < > |
Icon_OpenDataFolder=Buka folder data
; Status line on the "Installing" page while the collector Windows service is registered.
Run_RegisteringService=Mendaftarkan layanan Windows...
; Status line on the "Installing" page while the collector Windows service is started.
Run_StartingService=Memulai layanan...
; Description of the collector service shown in the Windows Services console (services.msc). Do not use double quotes (").
Run_ServiceDescription=Mengumpulkan tren baca-tulis SSD/HDD untuk melindungi ketahanan drive.
; Checkbox on the final wizard page. %1 = product name "Disk Activity Monitor".
Run_LaunchNow=Jalankan %1 sekarang

; Title of the wizard page shown while setup prepares the installation.
Progress_Title=Menyiapkan Disk Activity Monitor
; Subtitle of the wizard page shown while setup prepares the installation.
Progress_Description=Penyiapan sedang mengamankan folder dan mengganti instalasi yang ada.

; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingTarget=Memeriksa target penginstalan...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_ValidatingTarget=Memvalidasi target penginstalan...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_CheckingAppFolders=Memeriksa folder aplikasi...
; Progress status line; "Program Files" is the Windows folder name, keep it as is.
Status_ValidatingProgramFiles=Memvalidasi direktori Program Files...
; Progress status line while setup prepares the installation (the folder path is shown below it).
Status_SecuringAppDirectory=Mengamankan direktori aplikasi...
; Progress status line; the service directory holds the collector Windows service.
Status_SecuringServiceDirectory=Mengamankan direktori layanan...
; Progress status line; the tray directory holds the notification-area (tray) dashboard app.
Status_SecuringTrayDirectory=Mengamankan direktori baki...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_CheckingDataDirectory=Memeriksa direktori data pemantauan...
; Progress status line; "ProgramData" is the Windows folder name, keep it as is.
Status_ValidatingProgramData=Memvalidasi direktori ProgramData...
; Progress status line while setup prepares the folder that stores the monitoring database.
Status_SecuringDataDirectory=Mengamankan direktori data pemantauan...
; Progress status line; the tray application is the dashboard icon in the notification area.
Status_ClosingTray=Menutup aplikasi baki yang ada...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_StoppingService=Menghentikan layanan pengumpul...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_WaitingForServiceStop=Menunggu layanan pengumpul berhenti...
; Progress status line; the collector service is the Windows service that records disk activity.
Status_RemovingService=Menghapus layanan pengumpul sebelumnya...
; Progress status line shown while Windows finishes removing the old service registration.
Status_WaitingForServiceRemoval=Menunggu penghapusan layanan selesai...
; Progress status line; applies the keep/delete choice the user made for existing settings.
Status_ApplyingSettingsChoice=Menerapkan pilihan pengaturan Anda...
; Progress status line; applies the keep/delete choice the user made for the existing database.
Status_ApplyingDatabaseChoice=Menerapkan pilihan database Anda...

; Database details line for sizes under 1 KB. %1 = whole number of bytes, e.g. 512.
Database_ByteCount=%1 byte
; Database details line. %1 = file size, e.g. "12.50 MB" or "512 bytes".
Database_Size=Ukuran: %1
; Database details line. %1 = date and time the database file was created, e.g. "2026-03-14 9:05 AM".
Database_CollectingSince=Mengumpulkan sejak: %1
; Database details line. %1 = date and time the database file was last written, e.g. "2026-12-01 6:10 PM".
Database_LastUpdated=Terakhir diperbarui: %1
; Bold heading of the dialog that asks whether to keep the existing monitoring database.
Database_PromptTitle=Database pemantauan dari instalasi sebelumnya ditemukan
; Body of the database dialog. %1 = the database path followed by its Size/Collecting since/Last updated lines. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Database_PromptBody=%1%n%nPilih Pertahankan data yang ada untuk terus menambahkan ke riwayat ini, sehingga tren, riwayat ketahanan, dan log peringatan Anda tetap terbawa.%n%nPilih Hapus data yang ada untuk memulai database baru yang kosong. File yang ada diganti namanya dengan stempel waktu dan tetap di sampingnya agar Anda dapat memeriksa atau menghapusnya sendiri; penyiapan tidak menghapus riwayat Anda.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the database dialog.
Database_DeleteWarning=Ini mengganti database pemantauan aktif dengan database baru yang kosong. Tren, riwayat ketahanan, dan log peringatan Anda tidak akan lagi muncul di aplikasi. Database yang ada diganti namanya dengan stempel waktu dan tetap di samping database baru; penyiapan tidak menghapusnya.

; Bold heading of the dialog that asks whether to keep the settings of a previous installation.
Settings_PromptTitle=Pengaturan dari instalasi sebelumnya ditemukan
; Body of the settings dialog. "Keep existing data" and "Delete existing data" must match Retention_KeepButton and Retention_DeleteButton.
Settings_PromptBody=Pengaturan mesin, preferensi akun saat ini, atau kredensial API sudah ada.%n%nPilih Pertahankan data yang ada untuk menggunakan kembali nilai yang tersimpan. Pengaturan yang ditambahkan oleh versi ini menggunakan default barunya.%n%nPilih Hapus data yang ada untuk memulai dari pengaturan default dan menghapus kredensial API yang tersimpan. Riwayat pemantauan Anda tidak terpengaruh oleh pilihan ini.
; Warning shown (followed by Retention_DeleteConfirm) when the user clicks "Delete existing data" in the settings dialog.
Settings_DeleteWarning=Ini menghapus pengaturan mesin, preferensi akun saat ini, dan kredensial API yang tersimpan. Riwayat pemantauan tidak dihapus.

; Button in the settings and database dialogs (left button). Keep exactly one '&' accelerator.
Retention_DeleteButton=&Hapus data yang ada
; Default button in the settings and database dialogs (right button).
Retention_KeepButton=Pertahankan data yang ada
; Yes/No confirmation after clicking Retention_DeleteButton. %1 = Settings_DeleteWarning or Database_DeleteWarning.
Retention_DeleteConfirm=%1%n%nYakin ingin melanjutkan?

; Title bar of the dialog shown when the app is still running. %1 = product name "Disk Activity Monitor".
Running_Caption=Penyiapan %1
; Bold heading of the dialog shown when the tray app or collector service is still running.
Running_Title=Disk Activity Monitor harus ditutup sebelum penyiapan dilanjutkan
; Body of the "must close" dialog. "Close automatically" and "I've closed them - continue" refer to Running_AutomaticButton and Running_ManualButton; keep them consistent.
Running_Details=Penyiapan mendeteksi dasbor baki atau layanan pengumpul sedang berjalan. Keduanya harus dihentikan sebelum penyiapan menulis file aplikasi yang baru.%n%nPilih Tutup otomatis agar penyiapan menghentikannya sekarang. Atau tutup baki dan hentikan sendiri layanan Disk Activity Monitor, lalu klik Sudah saya tutup - lanjutkan.
; Default button of the "must close" dialog; setup stops the tray app and service itself. Three buttons share one width: keep it short.
Running_AutomaticButton=Tutup otomatis dan lanjutkan
; Button of the "must close" dialog; the user closed the app and service manually. Three buttons share one width: keep it short.
Running_ManualButton=Sudah saya tutup - lanjutkan
; Message box when the user clicked Running_ManualButton but the app is still running. Keep "I've closed them - continue" consistent with Running_ManualButton.
Running_StillRunning=Disk Activity Monitor masih berjalan.%n%nTutup dasbor baki dan hentikan layanan Disk Activity Monitor, lalu klik Sudah saya tutup - lanjutkan lagi.

; Setup error (shown on the "Preparing to Install" page). %1 = full path of the database file.
Error_DatabaseReparsePoint=Penyiapan menolak mengganti database yang dijangkau melalui titik reparse:%n%1
; Setup error. %1 = full path of the database file.
Error_DatabaseRename=Penyiapan tidak dapat mengganti nama database yang ada:%n%1%n%nTutup apa pun yang menggunakannya (termasuk dasbor baki) lalu jalankan penyiapan lagi.
; Setup error; "Program Files" is the Windows folder name, keep it as is.
Error_ProgramFilesReparsePoint=Penyiapan menolak menggunakan Program Files karena folder tersebut merupakan titik reparse.
; Setup error. %1 = the required installation folder, e.g. "C:\Program Files\Disk Activity Monitor".
Error_InstallLocation=Demi keamanan layanan, Disk Activity Monitor harus diinstal tepat di:%n%1
; Setup error about the program, service, or tray folders inside the installation folder.
Error_AppDirectoriesReparsePoint=Penyiapan menolak menggunakan direktori aplikasi, layanan, atau baki yang merupakan titik reparse.
; Setup error. %1 = the underlying Windows error message (may be in English).
Error_ExtractSecurityHelper=Penyiapan tidak dapat mengekstrak pembantu keamanan direktorinya: %1
; Setup error. %1 = folder path. %2 = exit code number of the PowerShell security helper, e.g. 1.
Error_SecureDirectory=Penyiapan tidak dapat memvalidasi atau mengamankan direktori ini tanpa mengikuti titik reparse:%n%1%nKode keluar pembantu keamanan: %2
; Setup error. %1 = the installation folder path.
Error_CreateAppDirectory=Penyiapan tidak dapat membuat direktori aplikasi:%n%1
; Setup error about the installation folder.
Error_AppDirectoryReparsePoint=Penyiapan menolak mengamankan direktori aplikasi yang merupakan titik reparse.
; Setup error; "ProgramData" is the Windows folder name, keep it as is.
Error_ProgramDataReparsePoint=Penyiapan menolak menggunakan ProgramData karena folder tersebut merupakan titik reparse.
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePoint=Penyiapan menolak menggunakan direktori data karena direktori tersebut merupakan titik reparse:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_CreateDataDirectory=Penyiapan tidak dapat membuat direktori data:%n%1
; Setup error. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryBecameReparsePoint=Penyiapan menolak mengamankan direktori data karena direktori tersebut menjadi titik reparse:%n%1
; Error message box shown when setup starts. %1 = path of the monitoring data folder, e.g. "C:\ProgramData\DiskActivityMonitor".
Error_DataDirectoryReparsePointAtStart=Penyiapan tidak dapat menggunakan direktori data Disk Activity Monitor karena direktori tersebut merupakan titik reparse.%n%n%1
; Setup or uninstall error. %1 = PowerShell exit code number, e.g. 1.
Error_StopTray=Penyiapan tidak dapat memeriksa atau menghentikan proses baki yang terinstal dengan aman. Kode keluar PowerShell: %1
; Setup error when PowerShell could not be started to look for running instances.
Error_InspectProcesses=Penyiapan tidak dapat memeriksa proses Disk Activity Monitor yang terinstal.
; Setup error. %1 = PowerShell exit code number, e.g. 1.
Error_InspectProcessesExitCode=Penyiapan tidak dapat memeriksa proses Disk Activity Monitor yang terinstal. Kode keluar PowerShell: %1
; Setup error after the user clicked Cancel in the "must close" dialog.
Error_CanceledBeforeClose=Penyiapan dibatalkan sebelum aplikasi yang sedang berjalan ditutup.
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileReparsePoint=Penyiapan menolak menghapus file pengaturan yang merupakan titik reparse:%n%1
; Setup or uninstall error. %1 = full path of the settings file.
Error_SettingsFileInUse=Penyiapan tidak dapat menghapus file pengaturan. Tutup program apa pun yang menggunakannya:%n%1
; Setup or uninstall error. %1 = path of the per-user settings folder, e.g. "C:\Users\Ana\AppData\Local\DiskActivityMonitor".
Error_SettingsDirectoryReparsePoint=Penyiapan menolak menghapus pengaturan melalui titik reparse:%n%1
; Setup error. %1 = service display name "Disk Activity Monitor". "Services console" and "Task Manager" are Windows tools: use their names in your Windows language.
Error_UnregisterService=Penyiapan tidak dapat membatalkan pendaftaran layanan "%1" yang ada.%nPenghapusan tetap tertunda selama masih ada yang membuka layanan tersebut.%n%nTutup konsol Layanan (services.msc) dan Pengelola Tugas, lalu jalankan penyiapan lagi.
; Error message box at the end of setup. %1 = service display name "Disk Activity Monitor". %2 = an "sc create ..." command line to copy (not translated).
Error_ServiceNotRegistered=Penyiapan selesai menyalin file, tetapi layanan "%1" tidak terdaftar.%n%nPengumpulan data tidak akan berjalan sampai layanan tersebut ada. Jalankan penyiapan lagi, atau daftarkan secara manual dengan:%n%2

; Yes/No message box when uninstalling. "Yes" and "No" are the message box buttons; use the words Windows shows on them in your language.
Uninstall_KeepSettingsPrompt=Apakah Anda ingin mempertahankan pengaturan Disk Activity Monitor untuk penginstalan ulang di masa mendatang?%n%nPilih Ya untuk mempertahankannya, atau Tidak untuk menghapus pengaturan mesin, preferensi, dan kredensial API yang tersimpan untuk akun Windows ini.%n%nRiwayat pemantauan Anda akan tetap ada di komputer ini apa pun pilihan Anda.
; Error message box after uninstall. %1 = one of the Error_Settings* messages above.
Uninstall_RemoveSettingsFailed=%1%n%nAnda dapat menghapus file secara manual setelah memeriksa jalurnya.
