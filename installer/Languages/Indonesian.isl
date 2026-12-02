; *** Inno Setup version 6.5.0+ Indonesian messages ***
;
; Terjemahan Bahasa Indonesia dari Default.isl Inno Setup 6.5 untuk penginstal Disk Activity Monitor.
; Terjemahan buatan pengguna untuk bahasa lain tersedia di:
;   https://jrsoftware.org/files/istrans/
;
; Catatan: Jangan menambahkan titik (.) di akhir pesan yang aslinya tidak memilikinya,
; karena Inno Setup menambahkan titik secara otomatis pada pesan tersebut (titik
; tambahan akan menghasilkan dua titik).

[LangOptions]
; The following three entries are very important. Be sure to read and
; understand the '[LangOptions] section' topic in the help file.
LanguageName=Bahasa Indonesia
LanguageID=$0421
; LanguageCodePage should always be set if possible, even if this file is Unicode
; For English it's set to zero anyway because English only uses ASCII characters
LanguageCodePage=1252
; If the language you are translating to requires special font faces or
; sizes, uncomment any of the following entries and change them accordingly.
;DialogFontName=
;DialogFontSize=9
;DialogFontBaseScaleWidth=7
;DialogFontBaseScaleHeight=15
;WelcomeFontName=Segoe UI
;WelcomeFontSize=14

[Messages]

; *** Judul aplikasi
SetupAppTitle=Penyiapan
SetupWindowTitle=Penyiapan - %1
UninstallAppTitle=Copot Instalan
UninstallAppFullTitle=Copot Instalan %1

; *** Lain-lain (umum)
InformationTitle=Informasi
ConfirmTitle=Konfirmasi
ErrorTitle=Kesalahan

; *** Pesan SetupLdr
SetupLdrStartupMessage=Ini akan menginstal %1. Apakah Anda ingin melanjutkan?
LdrCannotCreateTemp=Tidak dapat membuat file sementara. Penyiapan dibatalkan
LdrCannotExecTemp=Tidak dapat menjalankan file di direktori sementara. Penyiapan dibatalkan
HelpTextNote=

; *** Pesan kesalahan saat memulai
LastErrorMessage=%1.%n%nKesalahan %2: %3
SetupFileMissing=File %1 tidak ada di direktori penginstalan. Perbaiki masalah tersebut atau dapatkan salinan program yang baru.
SetupFileCorrupt=File penyiapan rusak. Dapatkan salinan program yang baru.
SetupFileCorruptOrWrongVer=File penyiapan rusak, atau tidak kompatibel dengan versi Penyiapan ini. Perbaiki masalah tersebut atau dapatkan salinan program yang baru.
InvalidParameter=Parameter yang tidak valid diberikan pada baris perintah:%n%n%1
SetupAlreadyRunning=Penyiapan sudah berjalan.
WindowsVersionNotSupported=Program ini tidak mendukung versi Windows yang dijalankan komputer Anda.
WindowsServicePackRequired=Program ini memerlukan %1 Service Pack %2 atau yang lebih baru.
NotOnThisPlatform=Program ini tidak akan berjalan di %1.
OnlyOnThisPlatform=Program ini harus dijalankan di %1.
OnlyOnTheseArchitectures=Program ini hanya dapat diinstal pada versi Windows yang dirancang untuk arsitektur prosesor berikut:%n%n%1
WinVersionTooLowError=Program ini memerlukan %1 versi %2 atau yang lebih baru.
WinVersionTooHighError=Program ini tidak dapat diinstal pada %1 versi %2 atau yang lebih baru.
AdminPrivilegesRequired=Anda harus masuk sebagai administrator saat menginstal program ini.
PowerUserPrivilegesRequired=Anda harus masuk sebagai administrator atau sebagai anggota grup Power Users saat menginstal program ini.
SetupAppRunningError=Penyiapan mendeteksi bahwa %1 sedang berjalan.%n%nTutup semua instansnya sekarang, lalu klik OK untuk melanjutkan, atau Batal untuk keluar.
UninstallAppRunningError=Program pencopot instalan mendeteksi bahwa %1 sedang berjalan.%n%nTutup semua instansnya sekarang, lalu klik OK untuk melanjutkan, atau Batal untuk keluar.

; *** Pertanyaan saat memulai
PrivilegesRequiredOverrideTitle=Pilih Mode Penginstalan
PrivilegesRequiredOverrideInstruction=Pilih mode penginstalan
PrivilegesRequiredOverrideText1=%1 dapat diinstal untuk semua pengguna (memerlukan hak administratif), atau hanya untuk Anda.
PrivilegesRequiredOverrideText2=%1 dapat diinstal hanya untuk Anda, atau untuk semua pengguna (memerlukan hak administratif).
PrivilegesRequiredOverrideAllUsers=Instal untuk &semua pengguna
PrivilegesRequiredOverrideAllUsersRecommended=Instal untuk &semua pengguna (disarankan)
PrivilegesRequiredOverrideCurrentUser=Instal hanya untuk s&aya
PrivilegesRequiredOverrideCurrentUserRecommended=Instal hanya untuk s&aya (disarankan)

; *** Kesalahan lain-lain
ErrorCreatingDir=Penyiapan tidak dapat membuat direktori "%1"
ErrorTooManyFilesInDir=Tidak dapat membuat file di direktori "%1" karena direktori tersebut berisi terlalu banyak file

; *** Pesan umum Penyiapan
ExitSetupTitle=Keluar dari Penyiapan
ExitSetupMessage=Penyiapan belum selesai. Jika Anda keluar sekarang, program tidak akan diinstal.%n%nAnda dapat menjalankan Penyiapan lagi di lain waktu untuk menyelesaikan penginstalan.%n%nKeluar dari Penyiapan?
AboutSetupMenuItem=&Tentang Penyiapan...
AboutSetupTitle=Tentang Penyiapan
AboutSetupMessage=%1 versi %2%n%3%n%nHalaman beranda %1:%n%4
AboutSetupNote=
TranslatorNote=

; *** Tombol
ButtonBack=< &Kembali
ButtonNext=&Berikutnya >
ButtonInstall=&Instal
ButtonOK=OK
ButtonCancel=Batal
ButtonYes=&Ya
ButtonYesToAll=Ya untuk &Semua
ButtonNo=&Tidak
ButtonNoToAll=T&idak untuk Semua
ButtonFinish=&Selesai
ButtonBrowse=&Telusuri...
ButtonWizardBrowse=T&elusuri...
ButtonNewFolder=&Buat Folder Baru

; *** Pesan dialog "Pilih Bahasa"
SelectLanguageTitle=Pilih Bahasa Penyiapan
SelectLanguageLabel=Pilih bahasa yang akan digunakan selama penginstalan.

; *** Teks umum wisaya
ClickNext=Klik Berikutnya untuk melanjutkan, atau Batal untuk keluar dari Penyiapan.
BeveledLabel=
BrowseDialogTitle=Telusuri Folder
BrowseDialogLabel=Pilih folder dalam daftar di bawah, lalu klik OK.
NewFolderName=Folder Baru

; *** Halaman wisaya "Selamat Datang"
WelcomeLabel1=Selamat Datang di Wisaya Penyiapan [name]
WelcomeLabel2=Ini akan menginstal [name/ver] di komputer Anda.%n%nAnda disarankan untuk menutup semua aplikasi lain sebelum melanjutkan.

; *** Halaman wisaya "Kata Sandi"
WizardPassword=Kata Sandi
PasswordLabel1=Penginstalan ini dilindungi kata sandi.
PasswordLabel3=Masukkan kata sandi, lalu klik Berikutnya untuk melanjutkan. Kata sandi peka huruf besar/kecil.
PasswordEditLabel=&Kata sandi:
IncorrectPassword=Kata sandi yang Anda masukkan salah. Coba lagi.

; *** Halaman wisaya "Perjanjian Lisensi"
WizardLicense=Perjanjian Lisensi
LicenseLabel=Baca informasi penting berikut sebelum melanjutkan.
LicenseLabel3=Baca Perjanjian Lisensi berikut. Anda harus menerima ketentuan perjanjian ini sebelum melanjutkan penginstalan.
LicenseAccepted=Saya &menerima perjanjian ini
LicenseNotAccepted=Saya &tidak menerima perjanjian ini

; *** Halaman wisaya "Informasi"
WizardInfoBefore=Informasi
InfoBeforeLabel=Baca informasi penting berikut sebelum melanjutkan.
InfoBeforeClickLabel=Jika Anda siap melanjutkan Penyiapan, klik Berikutnya.
WizardInfoAfter=Informasi
InfoAfterLabel=Baca informasi penting berikut sebelum melanjutkan.
InfoAfterClickLabel=Jika Anda siap melanjutkan Penyiapan, klik Berikutnya.

; *** Halaman wisaya "Informasi Pengguna"
WizardUserInfo=Informasi Pengguna
UserInfoDesc=Masukkan informasi Anda.
UserInfoName=&Nama Pengguna:
UserInfoOrg=&Organisasi:
UserInfoSerial=Nomor &Seri:
UserInfoNameRequired=Anda harus memasukkan nama.

; *** Halaman wisaya "Pilih Lokasi Tujuan"
WizardSelectDir=Pilih Lokasi Tujuan
SelectDirDesc=Di mana [name] harus diinstal?
SelectDirLabel3=Penyiapan akan menginstal [name] ke folder berikut.
SelectDirBrowseLabel=Untuk melanjutkan, klik Berikutnya. Jika Anda ingin memilih folder lain, klik Telusuri.
DiskSpaceGBLabel=Diperlukan ruang disk kosong setidaknya [gb] GB.
DiskSpaceMBLabel=Diperlukan ruang disk kosong setidaknya [mb] MB.
CannotInstallToNetworkDrive=Penyiapan tidak dapat menginstal ke drive jaringan.
CannotInstallToUNCPath=Penyiapan tidak dapat menginstal ke jalur UNC.
InvalidPath=Anda harus memasukkan jalur lengkap dengan huruf drive; misalnya:%n%nC:\APP%n%natau jalur UNC dengan format:%n%n\\server\share
InvalidDrive=Drive atau share UNC yang Anda pilih tidak ada atau tidak dapat diakses. Pilih yang lain.
DiskSpaceWarningTitle=Ruang Disk Tidak Cukup
DiskSpaceWarning=Penyiapan memerlukan ruang kosong setidaknya %1 KB untuk menginstal, tetapi drive yang dipilih hanya memiliki %2 KB yang tersedia.%n%nApakah Anda tetap ingin melanjutkan?
DirNameTooLong=Nama folder atau jalur terlalu panjang.
InvalidDirName=Nama folder tidak valid.
BadDirName32=Nama folder tidak boleh berisi karakter berikut:%n%n%1
DirExistsTitle=Folder Sudah Ada
DirExists=Folder:%n%n%1%n%nsudah ada. Apakah Anda tetap ingin menginstal ke folder tersebut?
DirDoesntExistTitle=Folder Tidak Ada
DirDoesntExist=Folder:%n%n%1%n%ntidak ada. Apakah Anda ingin folder tersebut dibuat?

; *** Halaman wisaya "Pilih Komponen"
WizardSelectComponents=Pilih Komponen
SelectComponentsDesc=Komponen mana yang harus diinstal?
SelectComponentsLabel2=Pilih komponen yang ingin Anda instal; kosongkan komponen yang tidak ingin Anda instal. Klik Berikutnya jika Anda siap melanjutkan.
FullInstallation=Penginstalan lengkap
; jika memungkinkan, jangan terjemahkan 'Compact' sebagai 'Minimal'
CompactInstallation=Penginstalan ringkas
CustomInstallation=Penginstalan kustom
NoUninstallWarningTitle=Komponen Sudah Ada
NoUninstallWarning=Penyiapan mendeteksi bahwa komponen berikut sudah terinstal di komputer Anda:%n%n%1%n%nMembatalkan pilihan komponen ini tidak akan mencopot instalannya.%n%nApakah Anda tetap ingin melanjutkan?
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=Pilihan saat ini memerlukan ruang disk setidaknya [gb] GB.
ComponentsDiskSpaceMBLabel=Pilihan saat ini memerlukan ruang disk setidaknya [mb] MB.

; *** Halaman wisaya "Pilih Tugas Tambahan"
WizardSelectTasks=Pilih Tugas Tambahan
SelectTasksDesc=Tugas tambahan apa yang harus dilakukan?
SelectTasksLabel2=Pilih tugas tambahan yang Anda ingin dilakukan Penyiapan saat menginstal [name], lalu klik Berikutnya.

; *** Halaman wisaya "Pilih Folder Menu Mulai"
WizardSelectProgramGroup=Pilih Folder Menu Mulai
SelectStartMenuFolderDesc=Di mana Penyiapan harus menempatkan pintasan program?
SelectStartMenuFolderLabel3=Penyiapan akan membuat pintasan program di folder Menu Mulai berikut.
SelectStartMenuFolderBrowseLabel=Untuk melanjutkan, klik Berikutnya. Jika Anda ingin memilih folder lain, klik Telusuri.
MustEnterGroupName=Anda harus memasukkan nama folder.
GroupNameTooLong=Nama folder atau jalur terlalu panjang.
InvalidGroupName=Nama folder tidak valid.
BadGroupName=Nama folder tidak boleh berisi karakter berikut:%n%n%1
NoProgramGroupCheck2=&Jangan buat folder Menu Mulai

; *** Halaman wisaya "Siap Menginstal"
WizardReady=Siap Menginstal
ReadyLabel1=Penyiapan kini siap untuk mulai menginstal [name] di komputer Anda.
ReadyLabel2a=Klik Instal untuk melanjutkan penginstalan, atau klik Kembali jika Anda ingin meninjau atau mengubah pengaturan.
ReadyLabel2b=Klik Instal untuk melanjutkan penginstalan.
ReadyMemoUserInfo=Informasi pengguna:
ReadyMemoDir=Lokasi tujuan:
ReadyMemoType=Jenis penyiapan:
ReadyMemoComponents=Komponen yang dipilih:
ReadyMemoGroup=Folder Menu Mulai:
ReadyMemoTasks=Tugas tambahan:

; *** Halaman wisaya TDownloadWizardPage dan DownloadTemporaryFile
DownloadingLabel2=Mengunduh file...
ButtonStopDownload=&Hentikan unduhan
StopDownload=Yakin ingin menghentikan unduhan?
ErrorDownloadAborted=Unduhan dibatalkan
ErrorDownloadFailed=Unduhan gagal: %1 %2
ErrorDownloadSizeFailed=Gagal mendapatkan ukuran: %1 %2
ErrorProgress=Kemajuan tidak valid: %1 dari %2
ErrorFileSize=Ukuran file tidak valid: diharapkan %1, ditemukan %2

; *** Halaman wisaya TExtractionWizardPage dan ExtractArchive
ExtractingLabel=Mengekstrak file...
ButtonStopExtraction=&Hentikan ekstraksi
StopExtraction=Yakin ingin menghentikan ekstraksi?
ErrorExtractionAborted=Ekstraksi dibatalkan
ErrorExtractionFailed=Ekstraksi gagal: %1

; *** Detail kegagalan ekstraksi arsip
ArchiveIncorrectPassword=Kata sandi salah
ArchiveIsCorrupted=Arsip rusak
ArchiveUnsupportedFormat=Format arsip tidak didukung

; *** Halaman wisaya "Bersiap Menginstal"
WizardPreparing=Bersiap Menginstal
PreparingDesc=Penyiapan sedang bersiap menginstal [name] di komputer Anda.
PreviousInstallNotCompleted=Penginstalan/penghapusan program sebelumnya belum selesai. Anda perlu memulai ulang komputer untuk menyelesaikan penginstalan tersebut.%n%nSetelah memulai ulang komputer, jalankan Penyiapan lagi untuk menyelesaikan penginstalan [name].
CannotContinue=Penyiapan tidak dapat dilanjutkan. Klik Batal untuk keluar.
ApplicationsFound=Aplikasi berikut menggunakan file yang perlu diperbarui oleh Penyiapan. Anda disarankan untuk mengizinkan Penyiapan menutup aplikasi ini secara otomatis.
ApplicationsFound2=Aplikasi berikut menggunakan file yang perlu diperbarui oleh Penyiapan. Anda disarankan untuk mengizinkan Penyiapan menutup aplikasi ini secara otomatis. Setelah penginstalan selesai, Penyiapan akan mencoba memulai ulang aplikasi tersebut.
CloseApplications=&Tutup aplikasi secara otomatis
DontCloseApplications=&Jangan tutup aplikasi
ErrorCloseApplications=Penyiapan tidak dapat menutup semua aplikasi secara otomatis. Anda disarankan untuk menutup semua aplikasi yang menggunakan file yang perlu diperbarui oleh Penyiapan sebelum melanjutkan.
PrepareToInstallNeedsRestart=Penyiapan harus memulai ulang komputer Anda. Setelah memulai ulang komputer, jalankan Penyiapan lagi untuk menyelesaikan penginstalan [name].%n%nApakah Anda ingin memulai ulang sekarang?

; *** Halaman wisaya "Menginstal"
WizardInstalling=Menginstal
InstallingLabel=Harap tunggu selagi Penyiapan menginstal [name] di komputer Anda.

; *** Halaman wisaya "Penyiapan Selesai"
FinishedHeadingLabel=Menyelesaikan Wisaya Penyiapan [name]
FinishedLabelNoIcons=Penyiapan telah selesai menginstal [name] di komputer Anda.
FinishedLabel=Penyiapan telah selesai menginstal [name] di komputer Anda. Aplikasi dapat dijalankan dengan memilih pintasan yang terinstal.
ClickFinish=Klik Selesai untuk keluar dari Penyiapan.
FinishedRestartLabel=Untuk menyelesaikan penginstalan [name], Penyiapan harus memulai ulang komputer Anda. Apakah Anda ingin memulai ulang sekarang?
FinishedRestartMessage=Untuk menyelesaikan penginstalan [name], Penyiapan harus memulai ulang komputer Anda.%n%nApakah Anda ingin memulai ulang sekarang?
ShowReadmeCheck=Ya, saya ingin melihat file README
YesRadio=&Ya, mulai ulang komputer sekarang
NoRadio=&Tidak, saya akan memulai ulang komputer nanti
; digunakan misalnya sebagai 'Jalankan MyProg.exe'
RunEntryExec=Jalankan %1
; digunakan misalnya sebagai 'Lihat Readme.txt'
RunEntryShellExec=Lihat %1

; *** Pesan "Penyiapan Memerlukan Disk Berikutnya"
ChangeDiskTitle=Penyiapan Memerlukan Disk Berikutnya
SelectDiskLabel2=Masukkan Disk %1 dan klik OK.%n%nJika file pada disk ini dapat ditemukan di folder selain yang ditampilkan di bawah, masukkan jalur yang benar atau klik Telusuri.
PathLabel=&Jalur:
FileNotInDir2=File "%1" tidak dapat ditemukan di "%2". Masukkan disk yang benar atau pilih folder lain.
SelectDirectoryLabel=Tentukan lokasi disk berikutnya.

; *** Pesan fase penginstalan
SetupAborted=Penyiapan tidak selesai.%n%nPerbaiki masalah tersebut dan jalankan Penyiapan lagi.
AbortRetryIgnoreSelectAction=Pilih tindakan
AbortRetryIgnoreRetry=&Coba lagi
AbortRetryIgnoreIgnore=&Abaikan kesalahan dan lanjutkan
AbortRetryIgnoreCancel=Batalkan penginstalan
RetryCancelSelectAction=Pilih tindakan
RetryCancelRetry=&Coba lagi
RetryCancelCancel=Batal

; *** Pesan status penginstalan
StatusClosingApplications=Menutup aplikasi...
StatusCreateDirs=Membuat direktori...
StatusExtractFiles=Mengekstrak file...
StatusDownloadFiles=Mengunduh file...
StatusCreateIcons=Membuat pintasan...
StatusCreateIniEntries=Membuat entri INI...
StatusCreateRegistryEntries=Membuat entri registri...
StatusRegisterFiles=Mendaftarkan file...
StatusSavingUninstall=Menyimpan informasi pencopotan instalan...
StatusRunProgram=Menyelesaikan penginstalan...
StatusRestartingApplications=Memulai ulang aplikasi...
StatusRollback=Mengembalikan perubahan...

; *** Kesalahan lain-lain
ErrorInternal2=Kesalahan internal: %1
ErrorFunctionFailedNoCode=%1 gagal
ErrorFunctionFailed=%1 gagal; kode %2
ErrorFunctionFailedWithMessage=%1 gagal; kode %2.%n%3
ErrorExecutingProgram=Tidak dapat menjalankan file:%n%1

; *** Kesalahan registri
ErrorRegOpenKey=Kesalahan saat membuka kunci registri:%n%1\%2
ErrorRegCreateKey=Kesalahan saat membuat kunci registri:%n%1\%2
ErrorRegWriteKey=Kesalahan saat menulis ke kunci registri:%n%1\%2

; *** Kesalahan INI
ErrorIniEntry=Kesalahan saat membuat entri INI di file "%1".

; *** Kesalahan penyalinan file
FileAbortRetryIgnoreSkipNotRecommended=&Lewati file ini (tidak disarankan)
FileAbortRetryIgnoreIgnoreNotRecommended=&Abaikan kesalahan dan lanjutkan (tidak disarankan)
SourceIsCorrupted=File sumber rusak
SourceDoesntExist=File sumber "%1" tidak ada
SourceVerificationFailed=Verifikasi file sumber gagal: %1
VerificationSignatureDoesntExist=File tanda tangan "%1" tidak ada
VerificationSignatureInvalid=File tanda tangan "%1" tidak valid
VerificationKeyNotFound=File tanda tangan "%1" menggunakan kunci yang tidak dikenal
VerificationFileNameIncorrect=Nama file salah
VerificationFileTagIncorrect=Tag file salah
VerificationFileSizeIncorrect=Ukuran file salah
VerificationFileHashIncorrect=Hash file salah
ExistingFileReadOnly2=File yang ada tidak dapat diganti karena ditandai hanya-baca.
ExistingFileReadOnlyRetry=&Hapus atribut hanya-baca dan coba lagi
ExistingFileReadOnlyKeepExisting=&Pertahankan file yang ada
ErrorReadingExistingDest=Terjadi kesalahan saat mencoba membaca file yang ada:
FileExistsSelectAction=Pilih tindakan
FileExists2=File sudah ada.
FileExistsOverwriteExisting=&Timpa file yang ada
FileExistsKeepExisting=&Pertahankan file yang ada
FileExistsOverwriteOrKeepAll=&Lakukan ini untuk konflik berikutnya
ExistingFileNewerSelectAction=Pilih tindakan
ExistingFileNewer2=File yang ada lebih baru daripada file yang coba diinstal oleh Penyiapan.
ExistingFileNewerOverwriteExisting=&Timpa file yang ada
ExistingFileNewerKeepExisting=&Pertahankan file yang ada (disarankan)
ExistingFileNewerOverwriteOrKeepAll=&Lakukan ini untuk konflik berikutnya
ErrorChangingAttr=Terjadi kesalahan saat mencoba mengubah atribut file yang ada:
ErrorCreatingTemp=Terjadi kesalahan saat mencoba membuat file di direktori tujuan:
ErrorReadingSource=Terjadi kesalahan saat mencoba membaca file sumber:
ErrorCopying=Terjadi kesalahan saat mencoba menyalin file:
ErrorDownloading=Terjadi kesalahan saat mencoba mengunduh file:
ErrorExtracting=Terjadi kesalahan saat mencoba mengekstrak arsip:
ErrorReplacingExistingFile=Terjadi kesalahan saat mencoba mengganti file yang ada:
ErrorRestartReplace=RestartReplace gagal:
ErrorRenamingTemp=Terjadi kesalahan saat mencoba mengganti nama file di direktori tujuan:
ErrorRegisterServer=Tidak dapat mendaftarkan DLL/OCX: %1
ErrorRegSvr32Failed=RegSvr32 gagal dengan kode keluar %1
ErrorRegisterTypeLib=Tidak dapat mendaftarkan pustaka jenis: %1

; *** Penanda nama tampilan pencopotan instalan
; digunakan misalnya sebagai 'Program Saya (32-bit)'
UninstallDisplayNameMark=%1 (%2)
; digunakan misalnya sebagai 'Program Saya (32-bit, Semua pengguna)'
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32-bit
UninstallDisplayNameMark64Bit=64-bit
UninstallDisplayNameMarkAllUsers=Semua pengguna
UninstallDisplayNameMarkCurrentUser=Pengguna saat ini

; *** Kesalahan setelah penginstalan
ErrorOpeningReadme=Terjadi kesalahan saat mencoba membuka file README.
ErrorRestartingComputer=Penyiapan tidak dapat memulai ulang komputer. Lakukan secara manual.

; *** Pesan program pencopot instalan
UninstallNotFound=File "%1" tidak ada. Tidak dapat mencopot instalan.
UninstallOpenError=File "%1" tidak dapat dibuka. Tidak dapat mencopot instalan
UninstallUnsupportedVer=File log pencopotan instalan "%1" menggunakan format yang tidak dikenali oleh versi program pencopot instalan ini. Tidak dapat mencopot instalan
UninstallUnknownEntry=Entri yang tidak dikenal (%1) ditemukan di log pencopotan instalan
ConfirmUninstall=Yakin ingin menghapus %1 beserta semua komponennya sepenuhnya?
UninstallOnlyOnWin64=Instalasi ini hanya dapat dicopot di Windows 64-bit.
OnlyAdminCanUninstall=Instalasi ini hanya dapat dicopot oleh pengguna dengan hak administratif.
UninstallStatusLabel=Harap tunggu selagi %1 dihapus dari komputer Anda.
UninstalledAll=%1 berhasil dihapus dari komputer Anda.
UninstalledMost=Pencopotan instalan %1 selesai.%n%nBeberapa elemen tidak dapat dihapus. Elemen tersebut dapat dihapus secara manual.
UninstalledAndNeedsRestart=Untuk menyelesaikan pencopotan instalan %1, komputer Anda harus dimulai ulang.%n%nApakah Anda ingin memulai ulang sekarang?
UninstallDataCorrupted=File "%1" rusak. Tidak dapat mencopot instalan

; *** Pesan fase pencopotan instalan
ConfirmDeleteSharedFileTitle=Hapus File Bersama?
ConfirmDeleteSharedFile2=Sistem menunjukkan bahwa file bersama berikut tidak lagi digunakan oleh program apa pun. Apakah Anda ingin program pencopot instalan menghapus file bersama ini?%n%nJika ada program yang masih menggunakan file ini dan file tersebut dihapus, program tersebut mungkin tidak berfungsi dengan baik. Jika Anda tidak yakin, pilih Tidak. Membiarkan file tersebut di sistem Anda tidak akan menimbulkan masalah.
SharedFileNameLabel=Nama file:
SharedFileLocationLabel=Lokasi:
WizardUninstalling=Status Pencopotan Instalan
StatusUninstalling=Mencopot instalan %1...

; *** Alasan pemblokiran matikan komputer
ShutdownBlockReasonInstallingApp=Menginstal %1.
ShutdownBlockReasonUninstallingApp=Mencopot instalan %1.

; Pesan kustom di bawah ini tidak digunakan oleh Penyiapan itu sendiri, tetapi jika Anda
; menggunakannya dalam skrip, Anda perlu menerjemahkannya.

[CustomMessages]

NameAndVersion=%1 versi %2
AdditionalIcons=Pintasan tambahan:
CreateDesktopIcon=Buat pintasan &desktop
CreateQuickLaunchIcon=Buat pintasan &Quick Launch
ProgramOnTheWeb=%1 di Web
UninstallProgram=Copot instalan %1
LaunchProgram=Jalankan %1
AssocFileExtension=&Kaitkan %1 dengan ekstensi file %2
AssocingFileExtension=Mengaitkan %1 dengan ekstensi file %2...
AutoStartProgramGroupDescription=Startup:
AutoStartProgram=Mulai %1 secara otomatis
AddonHostProgramNotFound=%1 tidak dapat ditemukan di folder yang Anda pilih.%n%nApakah Anda tetap ingin melanjutkan?
