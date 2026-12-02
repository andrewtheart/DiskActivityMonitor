; *** Inno Setup version 6.5.0+ Bengali messages ***
;
; To download user-contributed translations of this file, go to:
;   https://jrsoftware.org/files/istrans/
;
; Note: When translating this text, do not add periods (.) to the end of
; messages that didn't have them already, because on those messages Inno
; Setup adds the periods automatically (appending a period would result in
; two periods being displayed).

[LangOptions]
; The following three entries are very important. Be sure to read and
; understand the '[LangOptions] section' topic in the help file.
LanguageName=বাংলা
LanguageID=$0445
; LanguageCodePage should always be set if possible, even if this file is Unicode
; For English it's set to zero anyway because English only uses ASCII characters
LanguageCodePage=0
; If the language you are translating to requires special font faces or
; sizes, uncomment any of the following entries and change them accordingly.
;DialogFontName=
;DialogFontSize=9
;DialogFontBaseScaleWidth=7
;DialogFontBaseScaleHeight=15
;WelcomeFontName=Segoe UI
;WelcomeFontSize=14

[Messages]

; *** Application titles
SetupAppTitle=সেটআপ
SetupWindowTitle=সেটআপ - %1
UninstallAppTitle=আনইনস্টল
UninstallAppFullTitle=%1 আনইনস্টল

; *** Misc. common
InformationTitle=তথ্য
ConfirmTitle=নিশ্চিত করুন
ErrorTitle=ত্রুটি

; *** SetupLdr messages
SetupLdrStartupMessage=এটি %1 ইনস্টল করবে। আপনি কি চালিয়ে যেতে চান?
LdrCannotCreateTemp=একটি অস্থায়ী ফাইল তৈরি করা যায়নি। সেটআপ বাতিল করা হয়েছে
LdrCannotExecTemp=অস্থায়ী ডিরেক্টরিতে ফাইল চালানো যায়নি। সেটআপ বাতিল করা হয়েছে
HelpTextNote=

; *** Startup error messages
LastErrorMessage=%1।%n%nত্রুটি %2: %3
SetupFileMissing=ইনস্টলেশন ডিরেক্টরিতে %1 ফাইলটি নেই। অনুগ্রহ করে সমস্যাটি সমাধান করুন অথবা প্রোগ্রামটির একটি নতুন কপি সংগ্রহ করুন।
SetupFileCorrupt=সেটআপ ফাইলগুলো ক্ষতিগ্রস্ত। অনুগ্রহ করে প্রোগ্রামটির একটি নতুন কপি সংগ্রহ করুন।
SetupFileCorruptOrWrongVer=সেটআপ ফাইলগুলো ক্ষতিগ্রস্ত, অথবা সেটআপের এই সংস্করণের সাথে সামঞ্জস্যপূর্ণ নয়। অনুগ্রহ করে সমস্যাটি সমাধান করুন অথবা প্রোগ্রামটির একটি নতুন কপি সংগ্রহ করুন।
InvalidParameter=কমান্ড লাইনে একটি অবৈধ প্যারামিটার দেওয়া হয়েছে:%n%n%1
SetupAlreadyRunning=সেটআপ ইতিমধ্যে চলছে।
WindowsVersionNotSupported=এই প্রোগ্রামটি আপনার কম্পিউটারে চলমান Windows সংস্করণ সমর্থন করে না।
WindowsServicePackRequired=এই প্রোগ্রামের জন্য %1 Service Pack %2 বা তার পরবর্তী সংস্করণ প্রয়োজন।
NotOnThisPlatform=এই প্রোগ্রামটি %1-এ চলবে না।
OnlyOnThisPlatform=এই প্রোগ্রামটি অবশ্যই %1-এ চালাতে হবে।
OnlyOnTheseArchitectures=এই প্রোগ্রামটি শুধুমাত্র নিম্নলিখিত প্রসেসর আর্কিটেকচারের জন্য তৈরি Windows সংস্করণে ইনস্টল করা যাবে:%n%n%1
WinVersionTooLowError=এই প্রোগ্রামের জন্য %1 সংস্করণ %2 বা তার পরবর্তী সংস্করণ প্রয়োজন।
WinVersionTooHighError=এই প্রোগ্রামটি %1 সংস্করণ %2 বা তার পরবর্তী সংস্করণে ইনস্টল করা যাবে না।
AdminPrivilegesRequired=এই প্রোগ্রামটি ইনস্টল করার সময় আপনাকে অবশ্যই প্রশাসক হিসেবে সাইন ইন করে থাকতে হবে।
PowerUserPrivilegesRequired=এই প্রোগ্রামটি ইনস্টল করার সময় আপনাকে অবশ্যই প্রশাসক হিসেবে অথবা Power Users গ্রুপের সদস্য হিসেবে সাইন ইন করে থাকতে হবে।
SetupAppRunningError=সেটআপ শনাক্ত করেছে যে %1 বর্তমানে চলছে।%n%nঅনুগ্রহ করে এখনই এর সব ইনস্ট্যান্স বন্ধ করুন, তারপর চালিয়ে যেতে "ঠিক আছে" ক্লিক করুন, অথবা প্রস্থান করতে "বাতিল করুন" ক্লিক করুন।
UninstallAppRunningError=আনইনস্টলার শনাক্ত করেছে যে %1 বর্তমানে চলছে।%n%nঅনুগ্রহ করে এখনই এর সব ইনস্ট্যান্স বন্ধ করুন, তারপর চালিয়ে যেতে "ঠিক আছে" ক্লিক করুন, অথবা প্রস্থান করতে "বাতিল করুন" ক্লিক করুন।

; *** Startup questions
PrivilegesRequiredOverrideTitle=সেটআপের ইনস্টল মোড নির্বাচন করুন
PrivilegesRequiredOverrideInstruction=ইনস্টল মোড নির্বাচন করুন
PrivilegesRequiredOverrideText1=%1 সকল ব্যবহারকারীর জন্য (প্রশাসক অধিকার প্রয়োজন), অথবা শুধু আপনার জন্য ইনস্টল করা যাবে।
PrivilegesRequiredOverrideText2=%1 শুধু আপনার জন্য, অথবা সকল ব্যবহারকারীর জন্য (প্রশাসক অধিকার প্রয়োজন) ইনস্টল করা যাবে।
PrivilegesRequiredOverrideAllUsers=&সকল ব্যবহারকারীর জন্য ইনস্টল করুন
PrivilegesRequiredOverrideAllUsersRecommended=&সকল ব্যবহারকারীর জন্য ইনস্টল করুন (প্রস্তাবিত)
PrivilegesRequiredOverrideCurrentUser=শুধু &আমার জন্য ইনস্টল করুন
PrivilegesRequiredOverrideCurrentUserRecommended=শুধু &আমার জন্য ইনস্টল করুন (প্রস্তাবিত)

; *** Misc. errors
ErrorCreatingDir=সেটআপ "%1" ডিরেক্টরিটি তৈরি করতে পারেনি
ErrorTooManyFilesInDir=অনেক বেশি ফাইল থাকায় "%1" ডিরেক্টরিতে একটি ফাইল তৈরি করা যায়নি

; *** Setup common messages
ExitSetupTitle=সেটআপ থেকে প্রস্থান
ExitSetupMessage=সেটআপ সম্পূর্ণ হয়নি। আপনি এখন প্রস্থান করলে প্রোগ্রামটি ইনস্টল হবে না।%n%nইনস্টলেশন সম্পূর্ণ করতে আপনি পরে অন্য কোনো সময় আবার সেটআপ চালাতে পারেন।%n%nসেটআপ থেকে প্রস্থান করবেন?
AboutSetupMenuItem=&সেটআপ সম্পর্কে...
AboutSetupTitle=সেটআপ সম্পর্কে
AboutSetupMessage=%1 সংস্করণ %2%n%3%n%n%1 হোম পেজ:%n%4
AboutSetupNote=
TranslatorNote=

; *** Buttons
ButtonBack=< পি&ছনে
ButtonNext=&পরবর্তী >
ButtonInstall=&ইনস্টল করুন
ButtonOK=ঠিক আছে
ButtonCancel=বাতিল করুন
ButtonYes=&হ্যাঁ
ButtonYesToAll=&সবগুলোর জন্য হ্যাঁ
ButtonNo=&না
ButtonNoToAll=সবগুলোর &জন্য না
ButtonFinish=&সমাপ্ত
ButtonBrowse=&ব্রাউজ করুন...
ButtonWizardBrowse=&ব্রাউজ করুন...
ButtonNewFolder=&নতুন ফোল্ডার তৈরি করুন

; *** "Select Language" dialog messages
SelectLanguageTitle=সেটআপের ভাষা নির্বাচন করুন
SelectLanguageLabel=ইনস্টলেশনের সময় ব্যবহার করার জন্য ভাষা নির্বাচন করুন।

; *** Common wizard text
ClickNext=চালিয়ে যেতে "পরবর্তী" ক্লিক করুন, অথবা সেটআপ থেকে প্রস্থান করতে "বাতিল করুন" ক্লিক করুন।
BeveledLabel=
BrowseDialogTitle=ফোল্ডার ব্রাউজ করুন
BrowseDialogLabel=নিচের তালিকা থেকে একটি ফোল্ডার নির্বাচন করুন, তারপর "ঠিক আছে" ক্লিক করুন।
NewFolderName=নতুন ফোল্ডার

; *** "Welcome" wizard page
WelcomeLabel1=[name] সেটআপ উইজার্ডে স্বাগতম
WelcomeLabel2=এটি আপনার কম্পিউটারে [name/ver] ইনস্টল করবে।%n%nচালিয়ে যাওয়ার আগে অন্য সব অ্যাপ্লিকেশন বন্ধ করার পরামর্শ দেওয়া হচ্ছে।

; *** "Password" wizard page
WizardPassword=পাসওয়ার্ড
PasswordLabel1=এই ইনস্টলেশনটি পাসওয়ার্ড দ্বারা সুরক্ষিত।
PasswordLabel3=অনুগ্রহ করে পাসওয়ার্ডটি দিন, তারপর চালিয়ে যেতে "পরবর্তী" ক্লিক করুন। পাসওয়ার্ডে বড় ও ছোট হাতের অক্ষর আলাদাভাবে গণ্য হয়।
PasswordEditLabel=পাস&ওয়ার্ড:
IncorrectPassword=আপনার দেওয়া পাসওয়ার্ডটি সঠিক নয়। অনুগ্রহ করে আবার চেষ্টা করুন।

; *** "License Agreement" wizard page
WizardLicense=লাইসেন্স চুক্তি
LicenseLabel=চালিয়ে যাওয়ার আগে অনুগ্রহ করে নিম্নলিখিত গুরুত্বপূর্ণ তথ্য পড়ুন।
LicenseLabel3=অনুগ্রহ করে নিম্নলিখিত লাইসেন্স চুক্তিটি পড়ুন। ইনস্টলেশন চালিয়ে যাওয়ার আগে আপনাকে অবশ্যই এই চুক্তির শর্তাবলি গ্রহণ করতে হবে।
LicenseAccepted=আমি চুক্তিটি &গ্রহণ করছি
LicenseNotAccepted=আমি চুক্তিটি গ্রহণ করছি &না

; *** "Information" wizard pages
WizardInfoBefore=তথ্য
InfoBeforeLabel=চালিয়ে যাওয়ার আগে অনুগ্রহ করে নিম্নলিখিত গুরুত্বপূর্ণ তথ্য পড়ুন।
InfoBeforeClickLabel=সেটআপ চালিয়ে যেতে প্রস্তুত হলে "পরবর্তী" ক্লিক করুন।
WizardInfoAfter=তথ্য
InfoAfterLabel=চালিয়ে যাওয়ার আগে অনুগ্রহ করে নিম্নলিখিত গুরুত্বপূর্ণ তথ্য পড়ুন।
InfoAfterClickLabel=সেটআপ চালিয়ে যেতে প্রস্তুত হলে "পরবর্তী" ক্লিক করুন।

; *** "User Information" wizard page
WizardUserInfo=ব্যবহারকারীর তথ্য
UserInfoDesc=অনুগ্রহ করে আপনার তথ্য লিখুন।
UserInfoName=&ব্যবহারকারীর নাম:
UserInfoOrg=&সংস্থা:
UserInfoSerial=সিরিয়াল &নম্বর:
UserInfoNameRequired=আপনাকে অবশ্যই একটি নাম লিখতে হবে।

; *** "Select Destination Location" wizard page
WizardSelectDir=গন্তব্য অবস্থান নির্বাচন করুন
SelectDirDesc=[name] কোথায় ইনস্টল করা হবে?
SelectDirLabel3=সেটআপ নিম্নলিখিত ফোল্ডারে [name] ইনস্টল করবে।
SelectDirBrowseLabel=চালিয়ে যেতে "পরবর্তী" ক্লিক করুন। অন্য কোনো ফোল্ডার নির্বাচন করতে চাইলে "ব্রাউজ করুন" ক্লিক করুন।
DiskSpaceGBLabel=কমপক্ষে [gb] GB খালি ডিস্ক স্থান প্রয়োজন।
DiskSpaceMBLabel=কমপক্ষে [mb] MB খালি ডিস্ক স্থান প্রয়োজন।
CannotInstallToNetworkDrive=সেটআপ কোনো নেটওয়ার্ক ড্রাইভে ইনস্টল করতে পারে না।
CannotInstallToUNCPath=সেটআপ কোনো UNC পাথে ইনস্টল করতে পারে না।
InvalidPath=আপনাকে অবশ্যই ড্রাইভ অক্ষরসহ একটি সম্পূর্ণ পাথ লিখতে হবে; উদাহরণস্বরূপ:%n%nC:\APP%n%nঅথবা এই আকারের একটি UNC পাথ:%n%n\\server\share
InvalidDrive=আপনার নির্বাচিত ড্রাইভ বা UNC শেয়ারটি বিদ্যমান নেই অথবা অ্যাক্সেসযোগ্য নয়। অনুগ্রহ করে অন্য একটি নির্বাচন করুন।
DiskSpaceWarningTitle=পর্যাপ্ত ডিস্ক স্থান নেই
DiskSpaceWarning=ইনস্টল করার জন্য সেটআপের কমপক্ষে %1 KB খালি স্থান প্রয়োজন, কিন্তু নির্বাচিত ড্রাইভে মাত্র %2 KB খালি আছে।%n%nতবুও কি আপনি চালিয়ে যেতে চান?
DirNameTooLong=ফোল্ডারের নাম বা পাথটি অনেক দীর্ঘ।
InvalidDirName=ফোল্ডারের নামটি বৈধ নয়।
BadDirName32=ফোল্ডারের নামে নিম্নলিখিত কোনো অক্ষর থাকতে পারবে না:%n%n%1
DirExistsTitle=ফোল্ডারটি বিদ্যমান
DirExists=এই ফোল্ডারটি:%n%n%1%n%nইতিমধ্যে বিদ্যমান। তবুও কি আপনি ওই ফোল্ডারে ইনস্টল করতে চান?
DirDoesntExistTitle=ফোল্ডারটি বিদ্যমান নেই
DirDoesntExist=এই ফোল্ডারটি:%n%n%1%n%nবিদ্যমান নেই। আপনি কি ফোল্ডারটি তৈরি করতে চান?

; *** "Select Components" wizard page
WizardSelectComponents=উপাদান নির্বাচন করুন
SelectComponentsDesc=কোন কোন উপাদান ইনস্টল করা হবে?
SelectComponentsLabel2=আপনি যে উপাদানগুলো ইনস্টল করতে চান সেগুলো নির্বাচন করুন; যেগুলো ইনস্টল করতে চান না সেগুলোর নির্বাচন সরিয়ে দিন। চালিয়ে যেতে প্রস্তুত হলে "পরবর্তী" ক্লিক করুন।
FullInstallation=সম্পূর্ণ ইনস্টলেশন
; if possible don't translate 'Compact' as 'Minimal' (I mean 'Minimal' in your language)
CompactInstallation=সংক্ষিপ্ত ইনস্টলেশন
CustomInstallation=কাস্টম ইনস্টলেশন
NoUninstallWarningTitle=উপাদানগুলো বিদ্যমান
NoUninstallWarning=সেটআপ শনাক্ত করেছে যে নিম্নলিখিত উপাদানগুলো ইতিমধ্যে আপনার কম্পিউটারে ইনস্টল করা আছে:%n%n%1%n%nএই উপাদানগুলোর নির্বাচন সরালে সেগুলো আনইনস্টল হবে না।%n%nতবুও কি আপনি চালিয়ে যেতে চান?
ComponentSize1=%1 KB
ComponentSize2=%1 MB
ComponentsDiskSpaceGBLabel=বর্তমান নির্বাচনের জন্য কমপক্ষে [gb] GB ডিস্ক স্থান প্রয়োজন।
ComponentsDiskSpaceMBLabel=বর্তমান নির্বাচনের জন্য কমপক্ষে [mb] MB ডিস্ক স্থান প্রয়োজন।

; *** "Select Additional Tasks" wizard page
WizardSelectTasks=অতিরিক্ত কাজ নির্বাচন করুন
SelectTasksDesc=কোন কোন অতিরিক্ত কাজ সম্পাদন করা হবে?
SelectTasksLabel2=[name] ইনস্টল করার সময় সেটআপ যে অতিরিক্ত কাজগুলো সম্পাদন করবে সেগুলো নির্বাচন করুন, তারপর "পরবর্তী" ক্লিক করুন।

; *** "Select Start Menu Folder" wizard page
WizardSelectProgramGroup=স্টার্ট মেনু ফোল্ডার নির্বাচন করুন
SelectStartMenuFolderDesc=সেটআপ প্রোগ্রামের শর্টকাটগুলো কোথায় রাখবে?
SelectStartMenuFolderLabel3=সেটআপ নিম্নলিখিত স্টার্ট মেনু ফোল্ডারে প্রোগ্রামের শর্টকাটগুলো তৈরি করবে।
SelectStartMenuFolderBrowseLabel=চালিয়ে যেতে "পরবর্তী" ক্লিক করুন। অন্য কোনো ফোল্ডার নির্বাচন করতে চাইলে "ব্রাউজ করুন" ক্লিক করুন।
MustEnterGroupName=আপনাকে অবশ্যই একটি ফোল্ডারের নাম লিখতে হবে।
GroupNameTooLong=ফোল্ডারের নাম বা পাথটি অনেক দীর্ঘ।
InvalidGroupName=ফোল্ডারের নামটি বৈধ নয়।
BadGroupName=ফোল্ডারের নামে নিম্নলিখিত কোনো অক্ষর থাকতে পারবে না:%n%n%1
NoProgramGroupCheck2=&স্টার্ট মেনু ফোল্ডার তৈরি করবেন না

; *** "Ready to Install" wizard page
WizardReady=ইনস্টল করার জন্য প্রস্তুত
ReadyLabel1=সেটআপ এখন আপনার কম্পিউটারে [name] ইনস্টল করা শুরু করার জন্য প্রস্তুত।
ReadyLabel2a=ইনস্টলেশন চালিয়ে যেতে "ইনস্টল করুন" ক্লিক করুন, অথবা কোনো সেটিংস পর্যালোচনা বা পরিবর্তন করতে চাইলে "পিছনে" ক্লিক করুন।
ReadyLabel2b=ইনস্টলেশন চালিয়ে যেতে "ইনস্টল করুন" ক্লিক করুন।
ReadyMemoUserInfo=ব্যবহারকারীর তথ্য:
ReadyMemoDir=গন্তব্য অবস্থান:
ReadyMemoType=সেটআপের ধরন:
ReadyMemoComponents=নির্বাচিত উপাদান:
ReadyMemoGroup=স্টার্ট মেনু ফোল্ডার:
ReadyMemoTasks=অতিরিক্ত কাজ:

; *** TDownloadWizardPage wizard page and DownloadTemporaryFile
DownloadingLabel2=ফাইল ডাউনলোড করা হচ্ছে...
ButtonStopDownload=&ডাউনলোড বন্ধ করুন
StopDownload=আপনি কি নিশ্চিতভাবে ডাউনলোড বন্ধ করতে চান?
ErrorDownloadAborted=ডাউনলোড বাতিল করা হয়েছে
ErrorDownloadFailed=ডাউনলোড ব্যর্থ হয়েছে: %1 %2
ErrorDownloadSizeFailed=আকার নির্ণয় ব্যর্থ হয়েছে: %1 %2
ErrorProgress=অবৈধ অগ্রগতি: %2-এর মধ্যে %1
ErrorFileSize=অবৈধ ফাইলের আকার: প্রত্যাশিত %1, পাওয়া গেছে %2

; *** TExtractionWizardPage wizard page and ExtractArchive
ExtractingLabel=ফাইল এক্সট্র্যাক্ট করা হচ্ছে...
ButtonStopExtraction=&এক্সট্র্যাকশন বন্ধ করুন
StopExtraction=আপনি কি নিশ্চিতভাবে এক্সট্র্যাকশন বন্ধ করতে চান?
ErrorExtractionAborted=এক্সট্র্যাকশন বাতিল করা হয়েছে
ErrorExtractionFailed=এক্সট্র্যাকশন ব্যর্থ হয়েছে: %1

; *** Archive extraction failure details
ArchiveIncorrectPassword=পাসওয়ার্ডটি ভুল
ArchiveIsCorrupted=আর্কাইভটি ক্ষতিগ্রস্ত
ArchiveUnsupportedFormat=আর্কাইভের ফরম্যাটটি সমর্থিত নয়

; *** "Preparing to Install" wizard page
WizardPreparing=ইনস্টল করার প্রস্তুতি নেওয়া হচ্ছে
PreparingDesc=সেটআপ আপনার কম্পিউটারে [name] ইনস্টল করার প্রস্তুতি নিচ্ছে।
PreviousInstallNotCompleted=পূর্ববর্তী একটি প্রোগ্রামের ইনস্টলেশন/অপসারণ সম্পূর্ণ হয়নি। সেই ইনস্টলেশন সম্পূর্ণ করতে আপনাকে কম্পিউটার রিস্টার্ট করতে হবে।%n%nকম্পিউটার রিস্টার্ট করার পর [name]-এর ইনস্টলেশন সম্পূর্ণ করতে আবার সেটআপ চালান।
CannotContinue=সেটআপ চালিয়ে যেতে পারছে না। প্রস্থান করতে অনুগ্রহ করে "বাতিল করুন" ক্লিক করুন।
ApplicationsFound=নিম্নলিখিত অ্যাপ্লিকেশনগুলো এমন ফাইল ব্যবহার করছে যেগুলো সেটআপকে আপডেট করতে হবে। সেটআপকে এই অ্যাপ্লিকেশনগুলো স্বয়ংক্রিয়ভাবে বন্ধ করার অনুমতি দেওয়ার পরামর্শ দেওয়া হচ্ছে।
ApplicationsFound2=নিম্নলিখিত অ্যাপ্লিকেশনগুলো এমন ফাইল ব্যবহার করছে যেগুলো সেটআপকে আপডেট করতে হবে। সেটআপকে এই অ্যাপ্লিকেশনগুলো স্বয়ংক্রিয়ভাবে বন্ধ করার অনুমতি দেওয়ার পরামর্শ দেওয়া হচ্ছে। ইনস্টলেশন সম্পূর্ণ হওয়ার পর সেটআপ অ্যাপ্লিকেশনগুলো রিস্টার্ট করার চেষ্টা করবে।
CloseApplications=&স্বয়ংক্রিয়ভাবে অ্যাপ্লিকেশনগুলো বন্ধ করুন
DontCloseApplications=অ্যাপ্লিকেশনগুলো বন্ধ করবেন &না
ErrorCloseApplications=সেটআপ স্বয়ংক্রিয়ভাবে সব অ্যাপ্লিকেশন বন্ধ করতে পারেনি। চালিয়ে যাওয়ার আগে, সেটআপকে আপডেট করতে হবে এমন ফাইল ব্যবহারকারী সব অ্যাপ্লিকেশন বন্ধ করার পরামর্শ দেওয়া হচ্ছে।
PrepareToInstallNeedsRestart=সেটআপকে অবশ্যই আপনার কম্পিউটার রিস্টার্ট করতে হবে। কম্পিউটার রিস্টার্ট করার পর [name]-এর ইনস্টলেশন সম্পূর্ণ করতে আবার সেটআপ চালান।%n%nআপনি কি এখনই রিস্টার্ট করতে চান?

; *** "Installing" wizard page
WizardInstalling=ইনস্টল করা হচ্ছে
InstallingLabel=সেটআপ আপনার কম্পিউটারে [name] ইনস্টল করার সময় অনুগ্রহ করে অপেক্ষা করুন।

; *** "Setup Completed" wizard page
FinishedHeadingLabel=[name] সেটআপ উইজার্ড সম্পূর্ণ করা হচ্ছে
FinishedLabelNoIcons=সেটআপ আপনার কম্পিউটারে [name] ইনস্টল করা শেষ করেছে।
FinishedLabel=সেটআপ আপনার কম্পিউটারে [name] ইনস্টল করা শেষ করেছে। ইনস্টল করা শর্টকাটগুলো নির্বাচন করে অ্যাপ্লিকেশনটি চালু করা যাবে।
ClickFinish=সেটআপ থেকে প্রস্থান করতে "সমাপ্ত" ক্লিক করুন।
FinishedRestartLabel=[name]-এর ইনস্টলেশন সম্পূর্ণ করতে সেটআপকে অবশ্যই আপনার কম্পিউটার রিস্টার্ট করতে হবে। আপনি কি এখনই রিস্টার্ট করতে চান?
FinishedRestartMessage=[name]-এর ইনস্টলেশন সম্পূর্ণ করতে সেটআপকে অবশ্যই আপনার কম্পিউটার রিস্টার্ট করতে হবে।%n%nআপনি কি এখনই রিস্টার্ট করতে চান?
ShowReadmeCheck=হ্যাঁ, আমি README ফাইলটি দেখতে চাই
YesRadio=&হ্যাঁ, এখনই কম্পিউটার রিস্টার্ট করুন
NoRadio=&না, আমি পরে কম্পিউটার রিস্টার্ট করব
; used for example as 'Run MyProg.exe'
RunEntryExec=%1 চালান
; used for example as 'View Readme.txt'
RunEntryShellExec=%1 দেখুন

; *** "Setup Needs the Next Disk" stuff
ChangeDiskTitle=সেটআপের পরবর্তী ডিস্ক প্রয়োজন
SelectDiskLabel2=অনুগ্রহ করে ডিস্ক %1 প্রবেশ করান এবং "ঠিক আছে" ক্লিক করুন।%n%nএই ডিস্কের ফাইলগুলো নিচে দেখানো ফোল্ডার ছাড়া অন্য কোনো ফোল্ডারে পাওয়া গেলে, সঠিক পাথ লিখুন অথবা "ব্রাউজ করুন" ক্লিক করুন।
PathLabel=&পাথ:
FileNotInDir2="%1" ফাইলটি "%2"-এ খুঁজে পাওয়া যায়নি। অনুগ্রহ করে সঠিক ডিস্ক প্রবেশ করান অথবা অন্য একটি ফোল্ডার নির্বাচন করুন।
SelectDirectoryLabel=অনুগ্রহ করে পরবর্তী ডিস্কের অবস্থান নির্দিষ্ট করুন।

; *** Installation phase messages
SetupAborted=সেটআপ সম্পূর্ণ হয়নি।%n%nঅনুগ্রহ করে সমস্যাটি সমাধান করুন এবং আবার সেটআপ চালান।
AbortRetryIgnoreSelectAction=পদক্ষেপ নির্বাচন করুন
AbortRetryIgnoreRetry=&আবার চেষ্টা করুন
AbortRetryIgnoreIgnore=ত্রুটি &উপেক্ষা করে চালিয়ে যান
AbortRetryIgnoreCancel=ইনস্টলেশন বাতিল করুন
RetryCancelSelectAction=পদক্ষেপ নির্বাচন করুন
RetryCancelRetry=&আবার চেষ্টা করুন
RetryCancelCancel=বাতিল করুন

; *** Installation status messages
StatusClosingApplications=অ্যাপ্লিকেশনগুলো বন্ধ করা হচ্ছে...
StatusCreateDirs=ডিরেক্টরি তৈরি করা হচ্ছে...
StatusExtractFiles=ফাইল এক্সট্র্যাক্ট করা হচ্ছে...
StatusDownloadFiles=ফাইল ডাউনলোড করা হচ্ছে...
StatusCreateIcons=শর্টকাট তৈরি করা হচ্ছে...
StatusCreateIniEntries=INI এন্ট্রি তৈরি করা হচ্ছে...
StatusCreateRegistryEntries=রেজিস্ট্রি এন্ট্রি তৈরি করা হচ্ছে...
StatusRegisterFiles=ফাইল নিবন্ধন করা হচ্ছে...
StatusSavingUninstall=আনইনস্টলের তথ্য সংরক্ষণ করা হচ্ছে...
StatusRunProgram=ইনস্টলেশন শেষ করা হচ্ছে...
StatusRestartingApplications=অ্যাপ্লিকেশনগুলো রিস্টার্ট করা হচ্ছে...
StatusRollback=পরিবর্তনগুলো ফিরিয়ে নেওয়া হচ্ছে...

; *** Misc. errors
ErrorInternal2=অভ্যন্তরীণ ত্রুটি: %1
ErrorFunctionFailedNoCode=%1 ব্যর্থ হয়েছে
ErrorFunctionFailed=%1 ব্যর্থ হয়েছে; কোড %2
ErrorFunctionFailedWithMessage=%1 ব্যর্থ হয়েছে; কোড %2।%n%3
ErrorExecutingProgram=ফাইল চালানো যায়নি:%n%1

; *** Registry errors
ErrorRegOpenKey=রেজিস্ট্রি কী খোলার সময় ত্রুটি:%n%1\%2
ErrorRegCreateKey=রেজিস্ট্রি কী তৈরি করার সময় ত্রুটি:%n%1\%2
ErrorRegWriteKey=রেজিস্ট্রি কী-তে লেখার সময় ত্রুটি:%n%1\%2

; *** INI errors
ErrorIniEntry="%1" ফাইলে INI এন্ট্রি তৈরি করার সময় ত্রুটি।

; *** File copying errors
FileAbortRetryIgnoreSkipNotRecommended=এই ফাইলটি &এড়িয়ে যান (প্রস্তাবিত নয়)
FileAbortRetryIgnoreIgnoreNotRecommended=ত্রুটি &উপেক্ষা করে চালিয়ে যান (প্রস্তাবিত নয়)
SourceIsCorrupted=উৎস ফাইলটি ক্ষতিগ্রস্ত
SourceDoesntExist=উৎস ফাইল "%1" বিদ্যমান নেই
SourceVerificationFailed=উৎস ফাইলের যাচাই ব্যর্থ হয়েছে: %1
VerificationSignatureDoesntExist=স্বাক্ষর ফাইল "%1" বিদ্যমান নেই
VerificationSignatureInvalid=স্বাক্ষর ফাইল "%1" অবৈধ
VerificationKeyNotFound=স্বাক্ষর ফাইল "%1" একটি অজানা কী ব্যবহার করে
VerificationFileNameIncorrect=ফাইলের নামটি ভুল
VerificationFileTagIncorrect=ফাইলের ট্যাগটি ভুল
VerificationFileSizeIncorrect=ফাইলের আকারটি ভুল
VerificationFileHashIncorrect=ফাইলের হ্যাশটি ভুল
ExistingFileReadOnly2=বিদ্যমান ফাইলটি প্রতিস্থাপন করা যায়নি, কারণ এটি শুধুমাত্র-পঠনযোগ্য হিসেবে চিহ্নিত।
ExistingFileReadOnlyRetry=শুধুমাত্র-পঠনযোগ্য বৈশিষ্ট্যটি &সরিয়ে আবার চেষ্টা করুন
ExistingFileReadOnlyKeepExisting=বিদ্যমান ফাইলটি &রাখুন
ErrorReadingExistingDest=বিদ্যমান ফাইলটি পড়ার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
FileExistsSelectAction=পদক্ষেপ নির্বাচন করুন
FileExists2=ফাইলটি ইতিমধ্যে বিদ্যমান।
FileExistsOverwriteExisting=বিদ্যমান ফাইলটি &ওভাররাইট করুন
FileExistsKeepExisting=বিদ্যমান ফাইলটি &রাখুন
FileExistsOverwriteOrKeepAll=পরবর্তী বিরোধগুলোর ক্ষেত্রেও &এটি করুন
ExistingFileNewerSelectAction=পদক্ষেপ নির্বাচন করুন
ExistingFileNewer2=সেটআপ যে ফাইলটি ইনস্টল করার চেষ্টা করছে, বিদ্যমান ফাইলটি তার চেয়ে নতুন।
ExistingFileNewerOverwriteExisting=বিদ্যমান ফাইলটি &ওভাররাইট করুন
ExistingFileNewerKeepExisting=বিদ্যমান ফাইলটি &রাখুন (প্রস্তাবিত)
ExistingFileNewerOverwriteOrKeepAll=পরবর্তী বিরোধগুলোর ক্ষেত্রেও &এটি করুন
ErrorChangingAttr=বিদ্যমান ফাইলের বৈশিষ্ট্য পরিবর্তন করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorCreatingTemp=গন্তব্য ডিরেক্টরিতে একটি ফাইল তৈরি করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorReadingSource=উৎস ফাইলটি পড়ার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorCopying=একটি ফাইল কপি করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorDownloading=একটি ফাইল ডাউনলোড করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorExtracting=একটি আর্কাইভ এক্সট্র্যাক্ট করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorReplacingExistingFile=বিদ্যমান ফাইলটি প্রতিস্থাপন করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorRestartReplace=RestartReplace ব্যর্থ হয়েছে:
ErrorRenamingTemp=গন্তব্য ডিরেক্টরিতে একটি ফাইলের নাম পরিবর্তন করার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে:
ErrorRegisterServer=DLL/OCX নিবন্ধন করা যায়নি: %1
ErrorRegSvr32Failed=RegSvr32 প্রস্থান কোড %1 সহ ব্যর্থ হয়েছে
ErrorRegisterTypeLib=টাইপ লাইব্রেরি নিবন্ধন করা যায়নি: %1

; *** Uninstall display name markings
; used for example as 'My Program (32-bit)'
UninstallDisplayNameMark=%1 (%2)
; used for example as 'My Program (32-bit, All users)'
UninstallDisplayNameMarks=%1 (%2, %3)
UninstallDisplayNameMark32Bit=32-বিট
UninstallDisplayNameMark64Bit=64-বিট
UninstallDisplayNameMarkAllUsers=সকল ব্যবহারকারী
UninstallDisplayNameMarkCurrentUser=বর্তমান ব্যবহারকারী

; *** Post-installation errors
ErrorOpeningReadme=README ফাইলটি খোলার চেষ্টা করার সময় একটি ত্রুটি ঘটেছে।
ErrorRestartingComputer=সেটআপ কম্পিউটারটি রিস্টার্ট করতে পারেনি। অনুগ্রহ করে ম্যানুয়ালি রিস্টার্ট করুন।

; *** Uninstaller messages
UninstallNotFound="%1" ফাইলটি বিদ্যমান নেই। আনইনস্টল করা যাচ্ছে না।
UninstallOpenError="%1" ফাইলটি খোলা যায়নি। আনইনস্টল করা যাচ্ছে না
UninstallUnsupportedVer=আনইনস্টল লগ ফাইল "%1" এমন একটি ফরম্যাটে আছে যা আনইনস্টলারের এই সংস্করণ চিনতে পারে না। আনইনস্টল করা যাচ্ছে না
UninstallUnknownEntry=আনইনস্টল লগে একটি অজানা এন্ট্রি (%1) পাওয়া গেছে
ConfirmUninstall=আপনি কি নিশ্চিতভাবে %1 এবং এর সব উপাদান সম্পূর্ণরূপে সরাতে চান?
UninstallOnlyOnWin64=এই ইনস্টলেশনটি শুধুমাত্র 64-বিট Windows-এ আনইনস্টল করা যাবে।
OnlyAdminCanUninstall=এই ইনস্টলেশনটি শুধুমাত্র প্রশাসক অধিকারসম্পন্ন কোনো ব্যবহারকারী আনইনস্টল করতে পারবেন।
UninstallStatusLabel=আপনার কম্পিউটার থেকে %1 সরানোর সময় অনুগ্রহ করে অপেক্ষা করুন।
UninstalledAll=আপনার কম্পিউটার থেকে %1 সফলভাবে সরানো হয়েছে।
UninstalledMost=%1 আনইনস্টল সম্পূর্ণ হয়েছে।%n%nকিছু আইটেম সরানো যায়নি। এগুলো ম্যানুয়ালি সরানো যাবে।
UninstalledAndNeedsRestart=%1-এর আনইনস্টলেশন সম্পূর্ণ করতে আপনার কম্পিউটার রিস্টার্ট করতে হবে।%n%nআপনি কি এখনই রিস্টার্ট করতে চান?
UninstallDataCorrupted="%1" ফাইলটি ক্ষতিগ্রস্ত। আনইনস্টল করা যাচ্ছে না

; *** Uninstallation phase messages
ConfirmDeleteSharedFileTitle=শেয়ার করা ফাইল সরাবেন?
ConfirmDeleteSharedFile2=সিস্টেম নির্দেশ করছে যে নিম্নলিখিত শেয়ার করা ফাইলটি আর কোনো প্রোগ্রাম ব্যবহার করছে না। আপনি কি চান আনইনস্টলার এই শেয়ার করা ফাইলটি সরিয়ে ফেলুক?%n%nকোনো প্রোগ্রাম এখনও এই ফাইলটি ব্যবহার করলে এবং এটি সরানো হলে, সেই প্রোগ্রামগুলো সঠিকভাবে কাজ নাও করতে পারে। আপনি নিশ্চিত না হলে "না" নির্বাচন করুন। ফাইলটি আপনার সিস্টেমে রেখে দিলে কোনো ক্ষতি হবে না।
SharedFileNameLabel=ফাইলের নাম:
SharedFileLocationLabel=অবস্থান:
WizardUninstalling=আনইনস্টলের অবস্থা
StatusUninstalling=%1 আনইনস্টল করা হচ্ছে...

; *** Shutdown block reasons
ShutdownBlockReasonInstallingApp=%1 ইনস্টল করা হচ্ছে।
ShutdownBlockReasonUninstallingApp=%1 আনইনস্টল করা হচ্ছে।

; The custom messages below aren't used by Setup itself, but if you make
; use of them in your scripts, you'll want to translate them.

[CustomMessages]

NameAndVersion=%1 সংস্করণ %2
AdditionalIcons=অতিরিক্ত শর্টকাট:
CreateDesktopIcon=একটি &ডেস্কটপ শর্টকাট তৈরি করুন
CreateQuickLaunchIcon=একটি &কুইক লঞ্চ শর্টকাট তৈরি করুন
ProgramOnTheWeb=ওয়েবে %1
UninstallProgram=%1 আনইনস্টল করুন
LaunchProgram=%1 চালু করুন
AssocFileExtension=%2 ফাইল এক্সটেনশনের সাথে %1 &সংযুক্ত করুন
AssocingFileExtension=%2 ফাইল এক্সটেনশনের সাথে %1 সংযুক্ত করা হচ্ছে...
AutoStartProgramGroupDescription=স্টার্টআপ:
AutoStartProgram=%1 স্বয়ংক্রিয়ভাবে চালু করুন
AddonHostProgramNotFound=আপনার নির্বাচিত ফোল্ডারে %1 খুঁজে পাওয়া যায়নি।%n%nতবুও কি আপনি চালিয়ে যেতে চান?
