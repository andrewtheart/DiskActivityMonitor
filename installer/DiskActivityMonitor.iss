; Inno Setup script for Disk Activity Monitor.
; Installs the collector as a Windows service (LocalSystem = elevated, visible in the
; Services snap-in) and the tray dashboard as a per-user app. Self-contained publish output,
; so no .NET runtime is required on the target machine.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppArch
  #define AppArch "x64"
#endif

#define AppName "Disk Activity Monitor"
#define ServiceName "DiskActivityMonitor"
#define ServiceDisplay "Disk Activity Monitor"
#define ServiceExe "DiskActivityMonitor.Service.exe"
#define TrayExe "DiskActivityMonitor.Tray.exe"
#define Publisher "Disk Activity Monitor"

[Setup]
AppId={{8B5F2E2A-7C3D-4F2B-9E1A-2D6C9F4A1B77}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#Publisher}
SetupMutex=Global\DiskActivityMonitor.Setup.SingleInstance
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
UsePreviousAppDir=no
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=DiskActivityMonitor-Setup-{#AppVersion}-{#AppArch}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\app.ico
UninstallDisplayName={#AppName}
WizardStyle=modern dark includetitlebar hidebevels
WizardSizePercent=115
WizardKeepAspectRatio=yes
WizardImageFile=assets\wizard-dark.png
WizardSmallImageFile=assets\wizard-small-dark.png
Compression=lzma2/max
SolidCompression=yes
PrivilegesRequired=admin
#if AppArch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
; We stop the service / tray ourselves in [Code], so don't let Inno prompt to close apps.
CloseApplications=no
; Setup picks the language matching the Windows display language (LanguageDetectionMethod
; default: uilanguage) and asks only when none of the [Languages] entries matches.
ShowLanguageDialog=auto

[Languages]
; Each entry: Inno Setup's wizard messages, then this app's [CustomMessages]
; (Languages\DiskActivityMonitor.<code>.isl). See installer\README.md.
Name: "english"; MessagesFile: "compiler:Default.isl,Languages\DiskActivityMonitor.en.isl"
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl,Languages\DiskActivityMonitor.zh-Hans.isl"
Name: "hindi"; MessagesFile: "Languages\Hindi.isl,Languages\DiskActivityMonitor.hi.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl,Languages\DiskActivityMonitor.es.isl"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl,Languages\DiskActivityMonitor.ar.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl,Languages\DiskActivityMonitor.fr.isl"
Name: "bengali"; MessagesFile: "Languages\Bengali.isl,Languages\DiskActivityMonitor.bn.isl"
Name: "portuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl,Languages\DiskActivityMonitor.pt.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl,Languages\DiskActivityMonitor.ru.isl"
Name: "indonesian"; MessagesFile: "Languages\Indonesian.isl,Languages\DiskActivityMonitor.id.isl"

[Tasks]
Name: "autostart"; Description: "{cm:Task_AutoStart}"
Name: "desktopicon"; Description: "{cm:Task_DesktopIcon}"; Flags: unchecked

[Files]
Source: "publish\service\*"; DestDir: "{app}\service"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "publish\tray\*";    DestDir: "{app}\tray";    Flags: recursesubdirs createallsubdirs ignoreversion
Source: "..\assets\app.ico"; DestDir: "{app}";          Flags: ignoreversion
Source: "..\scripts\secure-directory.ps1"; Flags: dontcopy

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\tray\{#TrayExe}"; Parameters: "--show"; WorkingDir: "{app}\tray"; IconFilename: "{app}\app.ico"
Name: "{group}\{cm:Icon_OpenDataFolder}"; Filename: "{commonappdata}\{#ServiceName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\tray\{#TrayExe}"; Parameters: "--show"; WorkingDir: "{app}\tray"; IconFilename: "{app}\app.ico"; Tasks: desktopicon
Name: "{commonstartup}\{#AppName}"; Filename: "{app}\tray\{#TrayExe}"; WorkingDir: "{app}\tray"; IconFilename: "{app}\app.ico"; Tasks: autostart

[Run]
; Register and start the Windows service (LocalSystem => runs elevated, shows in services.msc).
Filename: "{sys}\sc.exe"; Parameters: "create {#ServiceName} binPath= ""{app}\service\{#ServiceExe}"" start= auto obj= LocalSystem DisplayName= ""{#ServiceDisplay}"""; Flags: runhidden waituntilterminated; StatusMsg: "{cm:Run_RegisteringService}"
Filename: "{sys}\sc.exe"; Parameters: "description {#ServiceName} ""{cm:Run_ServiceDescription}"""; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "failure {#ServiceName} reset= 86400 actions= restart/5000/restart/5000/restart/5000"; Flags: runhidden waituntilterminated
Filename: "{sys}\sc.exe"; Parameters: "start {#ServiceName}"; Flags: runhidden waituntilterminated; StatusMsg: "{cm:Run_StartingService}"
; Launch the tray dashboard at the end of setup.
Filename: "{app}\tray\{#TrayExe}"; Parameters: "--show"; Description: "{cm:Run_LaunchNow,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\sc.exe"; Parameters: "stop {#ServiceName}"; Flags: runhidden waituntilterminated; RunOnceId: "StopSvc"
Filename: "{sys}\sc.exe"; Parameters: "delete {#ServiceName}"; Flags: runhidden waituntilterminated; RunOnceId: "DeleteSvc"

[Code]
const
  DamFileAttributeReparsePoint = $400;
  DamInvalidFileAttributes = $FFFFFFFF;
  InstallPreparationStepCount = 16;

var
  UseExistingSettings: Boolean;
  KeepExistingDatabase: Boolean;
  KeepSettingsAfterUninstall: Boolean;
  InstallProgressPage: TOutputProgressWizardPage;
  InstallProgressPosition: Integer;

type
  TDamSystemTime = record
    Year: Word;
    Month: Word;
    DayOfWeek: Word;
    Day: Word;
    Hour: Word;
    Minute: Word;
    Second: Word;
    Milliseconds: Word;
  end;

function GetFileAttributes(FileName: String): Cardinal;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function FileTimeToLocalFileTime(var FileTime: TFileTime; var LocalFileTime: TFileTime): Boolean;
  external 'FileTimeToLocalFileTime@kernel32.dll stdcall';

function FileTimeToSystemTime(var FileTime: TFileTime; var SystemTime: TDamSystemTime): Boolean;
  external 'FileTimeToSystemTime@kernel32.dll stdcall';

procedure InitializeWizard;
begin
  InstallProgressPage := CreateOutputProgressPage(
    CustomMessage('Progress_Title'),
    CustomMessage('Progress_Description'));
end;

procedure BeginInstallPreparation;
begin
  InstallProgressPosition := 0;
  if not WizardSilent then
  begin
    InstallProgressPage.SetText(CustomMessage('Status_CheckingTarget'), '');
    InstallProgressPage.SetProgress(0, InstallPreparationStepCount);
    InstallProgressPage.Show;
  end;
end;

procedure SetInstallPreparationStatus(Status: String; Detail: String);
begin
  if not WizardSilent then
  begin
    InstallProgressPage.SetText(Status, Detail);
    InstallProgressPage.SetProgress(InstallProgressPosition, InstallPreparationStepCount);
  end;
end;

procedure CompleteInstallPreparationStep;
begin
  InstallProgressPosition := InstallProgressPosition + 1;
  if not WizardSilent then
    InstallProgressPage.SetProgress(InstallProgressPosition, InstallPreparationStepCount);
end;

procedure FinishInstallPreparation;
begin
  if not WizardSilent then
    InstallProgressPage.Hide;
end;

function DataPath(): String;
begin
  Result := ExpandConstant('{commonappdata}\{#ServiceName}');
end;

function SettingsPath(): String;
begin
  Result := AddBackslash(DataPath()) + 'config.json';
end;

function UserSettingsDirectory(): String;
begin
  Result := ExpandConstant('{localappdata}\{#ServiceName}');
end;

function UserSettingsPath(): String;
begin
  Result := AddBackslash(UserSettingsDirectory()) + 'user-settings.json';
end;

function AiSecretsPath(): String;
begin
  Result := AddBackslash(UserSettingsDirectory()) + 'ai-secrets.json';
end;

function DatabasePath(): String;
begin
  Result := AddBackslash(DataPath()) + 'diskactivity.db';
end;

function IsReparsePoint(Path: String): Boolean;
var
  Attributes: Cardinal;
begin
  Attributes := GetFileAttributes(Path);
  Result := (Attributes <> DamInvalidFileAttributes) and
    ((Attributes and DamFileAttributeReparsePoint) <> 0);
end;

function IsSamePath(Path: String; ExpectedPath: String): Boolean;
begin
  Result := CompareText(
    AddBackslash(ExpandFileName(Path)),
    AddBackslash(ExpandFileName(ExpectedPath))) = 0;
end;

function PadTwoDigits(Value: Integer): String;
begin
  Result := IntToStr(Value);
  if Length(Result) < 2 then
    Result := '0' + Result;
end;

function FormatByteSize(Value: Int64): String;
var
  Scale: Int64;
  Suffix: String;
  Fraction: Integer;
begin
  if Value >= 1073741824 then
  begin
    Scale := 1073741824;
    Suffix := ' GB';
  end
  else if Value >= 1048576 then
  begin
    Scale := 1048576;
    Suffix := ' MB';
  end
  else if Value >= 1024 then
  begin
    Scale := 1024;
    Suffix := ' KB';
  end
  else
  begin
    Result := FmtMessage(CustomMessage('Database_ByteCount'), [IntToStr(Value)]);
    Exit;
  end;

  Fraction := ((Value mod Scale) * 100) div Scale;
  Result := IntToStr(Value div Scale) + '.' + PadTwoDigits(Fraction) + Suffix;
end;

function DescribeFileTime(var Value: TFileTime): String;
var
  LocalValue: TFileTime;
  Parts: TDamSystemTime;
  DisplayHour: Word;
  Designator: String;
begin
  Result := '';
  if not FileTimeToLocalFileTime(Value, LocalValue) then
    Exit;
  if not FileTimeToSystemTime(LocalValue, Parts) then
    Exit;
  DisplayHour := Parts.Hour;
  Designator := 'AM';
  if DisplayHour >= 12 then
    Designator := 'PM';
  if DisplayHour = 0 then
    DisplayHour := 12
  else if DisplayHour > 12 then
    DisplayHour := DisplayHour - 12;
  Result := IntToStr(Parts.Year) + '-' + PadTwoDigits(Parts.Month) + '-' + PadTwoDigits(Parts.Day) +
    ' ' + IntToStr(DisplayHour) + ':' + PadTwoDigits(Parts.Minute) + ' ' + Designator;
end;

// Size and dates make the keep-or-replace choice concrete instead of a blind guess.
function DescribeExistingDatabase(): String;
var
  FindRec: TFindRec;
  Size: Int64;
  Created: String;
  Updated: String;
begin
  Result := DatabasePath();
  try
    if FileSize64(DatabasePath(), Size) then
      Result := Result + #13#10 + FmtMessage(CustomMessage('Database_Size'), [FormatByteSize(Size)]);

    if FindFirst(DatabasePath(), FindRec) then
    begin
      try
        Created := DescribeFileTime(FindRec.CreationTime);
        Updated := DescribeFileTime(FindRec.LastWriteTime);
        if Created <> '' then
          Result := Result + #13#10 + FmtMessage(CustomMessage('Database_CollectingSince'), [Created]);
        if Updated <> '' then
          Result := Result + #13#10 + FmtMessage(CustomMessage('Database_LastUpdated'), [Updated]);
      finally
        FindClose(FindRec);
      end;
    end;
  except
    // The details are a convenience; never block setup because one could not be read.
  end;
end;

// Replacing history is destructive, so the old database is renamed rather than deleted.
function ArchiveExistingDatabase(var ErrorText: String): Boolean;
var
  ArchiveBase: String;
begin
  Result := True;
  if not FileExists(DatabasePath()) then
    Exit;

  Result := False;
  if IsReparsePoint(DataPath()) or IsReparsePoint(DatabasePath()) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_DatabaseReparsePoint'), [DatabasePath()]);
    Exit;
  end;

  ArchiveBase := AddBackslash(DataPath()) + 'diskactivity-replaced-' +
    GetDateTimeString('yyyymmdd-hhnnss', '-', '-');

  if not RenameFile(DatabasePath(), ArchiveBase + '.db') then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_DatabaseRename'), [DatabasePath()]);
    Exit;
  end;

  // The write-ahead log and shared-memory files belong to that database, not the new one.
  if FileExists(DatabasePath() + '-wal') then
    RenameFile(DatabasePath() + '-wal', ArchiveBase + '.db-wal');
  if FileExists(DatabasePath() + '-shm') then
    RenameFile(DatabasePath() + '-shm', ArchiveBase + '.db-shm');

  Result := True;
end;

function ValidateInstallDirectory(var ErrorText: String): Boolean;
var
  AppPath: String;
  ServicePath: String;
  TrayPath: String;
begin
  Result := False;
  AppPath := ExpandConstant('{app}');
  ServicePath := AddBackslash(AppPath) + 'service';
  TrayPath := AddBackslash(AppPath) + 'tray';

  if IsReparsePoint(ExpandConstant('{autopf}')) then
  begin
    ErrorText := CustomMessage('Error_ProgramFilesReparsePoint');
    Exit;
  end;

  if not IsSamePath(AppPath, ExpandConstant('{autopf}\{#AppName}')) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_InstallLocation'), [ExpandConstant('{autopf}\{#AppName}')]);
    Exit;
  end;

  if (DirExists(AppPath) and IsReparsePoint(AppPath)) or
     (DirExists(ServicePath) and IsReparsePoint(ServicePath)) or
     (DirExists(TrayPath) and IsReparsePoint(TrayPath)) then
  begin
    ErrorText := CustomMessage('Error_AppDirectoriesReparsePoint');
    Exit;
  end;

  Result := True;
end;

function PowerShellLiteral(Value: String): String;
begin
  StringChangeEx(Value, '''', '''''', True);
  Result := '''' + Value + '''';
end;

function RunDirectorySecurity(Path: String; Profile: String; var ErrorText: String): Boolean;
var
  ResultCode: Integer;
  Parameters: String;
  ErrorFile: String;
  HelperDetail: AnsiString;
begin
  Result := False;
  try
    ExtractTemporaryFile('secure-directory.ps1');
  except
    ErrorText := FmtMessage(CustomMessage('Error_ExtractSecurityHelper'), [GetExceptionMessage()]);
    Exit;
  end;
  ErrorFile := ExpandConstant('{tmp}\dam-security-error.txt');
  DeleteFile(ErrorFile);
  Parameters := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "%s" -Path "%s" -Profile %s -ErrorFile "%s"';
  Parameters := Format(Parameters, [ExpandConstant('{tmp}\secure-directory.ps1'), Path, Profile, ErrorFile]);
  ResultCode := -1;
  if (not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
      Parameters, '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_SecureDirectory'), [Path, IntToStr(ResultCode)]);
    if LoadStringFromFile(ErrorFile, HelperDetail) then
      ErrorText := ErrorText + #13#10 + #13#10 + String(HelperDetail);
    Exit;
  end;
  Result := True;
end;

function SecureApplicationDirectory(var ErrorText: String): Boolean;
var
  AppPath: String;
  ServicePath: String;
  TrayPath: String;
begin
  Result := False;
  AppPath := ExpandConstant('{app}');
  ServicePath := AddBackslash(AppPath) + 'service';
  TrayPath := AddBackslash(AppPath) + 'tray';

  SetInstallPreparationStatus(CustomMessage('Status_CheckingAppFolders'), AppPath);
  if not ForceDirectories(AppPath) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_CreateAppDirectory'), [AppPath]);
    Exit;
  end;
  if IsReparsePoint(AppPath) then
  begin
    ErrorText := CustomMessage('Error_AppDirectoryReparsePoint');
    Exit;
  end;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_ValidatingProgramFiles'), ExpandConstant('{autopf}'));
  if not RunDirectorySecurity(ExpandConstant('{autopf}'), 'Validate', ErrorText) then
    Exit;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_SecuringAppDirectory'), AppPath);
  if not RunDirectorySecurity(AppPath, 'Install', ErrorText) then
    Exit;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_SecuringServiceDirectory'), ServicePath);
  if DirExists(ServicePath) and
     (not RunDirectorySecurity(ServicePath, 'Install', ErrorText)) then
    Exit;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_SecuringTrayDirectory'), TrayPath);
  if DirExists(TrayPath) and
     (not RunDirectorySecurity(TrayPath, 'Install', ErrorText)) then
    Exit;
  CompleteInstallPreparationStep;
  Result := True;
end;

function SecureDataDirectory(var ErrorText: String): Boolean;
begin
  Result := False;
  SetInstallPreparationStatus(CustomMessage('Status_CheckingDataDirectory'), DataPath());
  if IsReparsePoint(ExpandConstant('{commonappdata}')) then
  begin
    ErrorText := CustomMessage('Error_ProgramDataReparsePoint');
    Exit;
  end;
  if DirExists(DataPath()) and IsReparsePoint(DataPath()) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_DataDirectoryReparsePoint'), [DataPath()]);
    Exit;
  end;

  if not ForceDirectories(DataPath()) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_CreateDataDirectory'), [DataPath()]);
    Exit;
  end;

  if IsReparsePoint(DataPath()) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_DataDirectoryBecameReparsePoint'), [DataPath()]);
    Exit;
  end;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_ValidatingProgramData'), ExpandConstant('{commonappdata}'));
  if not RunDirectorySecurity(ExpandConstant('{commonappdata}'), 'Validate', ErrorText) then
    Exit;
  CompleteInstallPreparationStep;

  SetInstallPreparationStatus(CustomMessage('Status_SecuringDataDirectory'), DataPath());
  if not RunDirectorySecurity(DataPath(), 'Data', ErrorText) then
    Exit;
  CompleteInstallPreparationStep;
  Result := True;
end;

function StopInstalledTray(var ErrorText: String): Boolean;
var
  ResultCode: Integer;
  Script: String;
  Parameters: String;
  TargetPath: String;
begin
  Result := False;
  TargetPath := ExpandConstant('{app}\tray\{#TrayExe}');
  Script := '$ErrorActionPreference = ''Stop''; ' +
    '$target = [IO.Path]::GetFullPath(' + PowerShellLiteral(TargetPath) + '); ' +
    'Get-CimInstance Win32_Process -Filter ' +
      PowerShellLiteral('Name = ''{#TrayExe}''') + ' | ' +
    'Where-Object { $_.ExecutablePath -and ' +
      '[string]::Equals([IO.Path]::GetFullPath($_.ExecutablePath), $target, ' +
      '[StringComparison]::OrdinalIgnoreCase) } | ' +
    'ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction Stop }';
  Parameters := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Script + '"';
  if (not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Parameters,
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode)) or (ResultCode <> 0) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_StopTray'), [IntToStr(ResultCode)]);
    Exit;
  end;
  Sleep(500);
  Result := True;
end;

function GetInstalledInstancesRunning(var Running: Boolean; var ErrorText: String): Boolean;
var
  ResultCode: Integer;
  Script: String;
  Parameters: String;
  TargetPath: String;
begin
  Result := False;
  Running := False;
  TargetPath := ExpandConstant('{app}\tray\{#TrayExe}');
  Script := '$ErrorActionPreference = ''Stop''; ' +
    '$target = [IO.Path]::GetFullPath(' + PowerShellLiteral(TargetPath) + '); ' +
    '$tray = @(Get-CimInstance Win32_Process -Filter ' +
      PowerShellLiteral('Name = ''{#TrayExe}''') + ' | ' +
      'Where-Object { $_.ExecutablePath -and ' +
        '[string]::Equals([IO.Path]::GetFullPath($_.ExecutablePath), $target, ' +
        '[StringComparison]::OrdinalIgnoreCase) }); ' +
    '$service = Get-Service -Name ' + PowerShellLiteral('{#ServiceName}') +
      ' -ErrorAction SilentlyContinue; ' +
    'if (($tray.Count -gt 0) -or ($service -and $service.Status -ne ''Stopped'')) { exit 10 }; exit 0';
  Parameters := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Script + '"';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Parameters,
      '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    ErrorText := CustomMessage('Error_InspectProcesses');
    Exit;
  end;
  if (ResultCode <> 0) and (ResultCode <> 10) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_InspectProcessesExitCode'), [IntToStr(ResultCode)]);
    Exit;
  end;
  Running := ResultCode = 10;
  Result := True;
end;

function ShowRunningInstancesPrompt(): Integer;
var
  PromptForm: TSetupForm;
  Title: TNewStaticText;
  Details: TNewStaticText;
  AutomaticButton: TNewButton;
  ManualButton: TNewButton;
  CancelButton: TNewButton;
  FormWidth, ContentLeft, ContentWidth, ButtonWidth, ButtonTop: Integer;
begin
  FormWidth := ScaleX(620);
  ContentLeft := ScaleX(24);
  PromptForm := CreateCustomForm(FormWidth, ScaleY(236), True, True);
  try
    PromptForm.Caption := FmtMessage(CustomMessage('Running_Caption'), ['{#AppName}']);

    // Translated captions can be far wider than the English ones; widen the form so the three
    // equal buttons always fit side by side.
    ButtonWidth := PromptForm.CalculateButtonWidth([
      CustomMessage('Running_AutomaticButton'),
      CustomMessage('Running_ManualButton'),
      SetupMessage(msgButtonCancel)]);
    if (2 * ContentLeft) + (3 * ButtonWidth) + (2 * ScaleX(8)) > PromptForm.ClientWidth then
      PromptForm.ClientWidth := (2 * ContentLeft) + (3 * ButtonWidth) + (2 * ScaleX(8));
    ContentWidth := PromptForm.ClientWidth - (2 * ContentLeft);

    Title := TNewStaticText.Create(PromptForm);
    Title.Parent := PromptForm;
    Title.Left := ContentLeft;
    Title.Top := ScaleY(22);
    Title.Width := ContentWidth;
    Title.WordWrap := True;
    Title.Font.Style := [fsBold];
    Title.Caption := CustomMessage('Running_Title');
    Title.AdjustHeight;

    Details := TNewStaticText.Create(PromptForm);
    Details.Parent := PromptForm;
    Details.Left := ContentLeft;
    Details.Top := Title.Top + Title.Height + ScaleY(14);
    Details.Width := ContentWidth;
    Details.WordWrap := True;
    Details.Caption := CustomMessage('Running_Details');
    Details.AdjustHeight;

    // Longer translated text wraps onto more lines; grow the form so it never runs into the buttons.
    if Details.Top + Details.Height + ScaleY(20) + ScaleY(47) > PromptForm.ClientHeight then
      PromptForm.ClientHeight := Details.Top + Details.Height + ScaleY(20) + ScaleY(47);
    ButtonTop := PromptForm.ClientHeight - ScaleY(47);

    AutomaticButton := TNewButton.Create(PromptForm);
    AutomaticButton.Parent := PromptForm;
    AutomaticButton.Caption := CustomMessage('Running_AutomaticButton');
    AutomaticButton.ModalResult := mrYes;
    AutomaticButton.Width := ButtonWidth;
    AutomaticButton.Left := ContentLeft;
    AutomaticButton.Top := ButtonTop;
    AutomaticButton.Default := True;

    ManualButton := TNewButton.Create(PromptForm);
    ManualButton.Parent := PromptForm;
    ManualButton.Caption := CustomMessage('Running_ManualButton');
    ManualButton.ModalResult := mrOk;
    ManualButton.Width := ButtonWidth;
    ManualButton.Left := AutomaticButton.Left + ButtonWidth + ScaleX(8);
    ManualButton.Top := ButtonTop;

    CancelButton := TNewButton.Create(PromptForm);
    CancelButton.Parent := PromptForm;
    CancelButton.Caption := SetupMessage(msgButtonCancel);
    CancelButton.ModalResult := mrCancel;
    CancelButton.Width := ButtonWidth;
    CancelButton.Left := ManualButton.Left + ButtonWidth + ScaleX(8);
    CancelButton.Top := ButtonTop;
    CancelButton.Cancel := True;

    Result := PromptForm.ShowModal();
  finally
    PromptForm.Free();
  end;
end;

function ConfirmRunningInstancesCanClose(var ErrorText: String): Boolean;
var
  Running: Boolean;
  Choice: Integer;
begin
  Result := False;
  if not GetInstalledInstancesRunning(Running, ErrorText) then
    Exit;
  if not Running then
  begin
    Result := True;
    Exit;
  end;

  // Unattended installs keep the established behavior: setup stops exact installed instances.
  if WizardSilent then
  begin
    Result := True;
    Exit;
  end;

  while True do
  begin
    Choice := ShowRunningInstancesPrompt();
    if Choice = mrYes then
    begin
      Result := True;
      Exit;
    end;
    if Choice <> mrOk then
    begin
      ErrorText := CustomMessage('Error_CanceledBeforeClose');
      Exit;
    end;

    if not GetInstalledInstancesRunning(Running, ErrorText) then
      Exit;
    if not Running then
    begin
      Result := True;
      Exit;
    end;

    MsgBox(CustomMessage('Running_StillRunning'), mbInformation, MB_OK);
  end;
end;

function DeleteRegularFile(Path: String; var ErrorText: String): Boolean;
begin
  Result := False;
  if IsReparsePoint(Path) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_SettingsFileReparsePoint'), [Path]);
    Exit;
  end;
  if FileExists(Path) and (not DeleteFile(Path)) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_SettingsFileInUse'), [Path]);
    Exit;
  end;
  Result := True;
end;

function DeleteSelectedSettings(var ErrorText: String): Boolean;
begin
  Result := False;
  if DirExists(UserSettingsDirectory()) and IsReparsePoint(UserSettingsDirectory()) then
  begin
    ErrorText := FmtMessage(CustomMessage('Error_SettingsDirectoryReparsePoint'), [UserSettingsDirectory()]);
    Exit;
  end;
  if not DeleteRegularFile(SettingsPath(), ErrorText) then
    Exit;
  if not DeleteRegularFile(SettingsPath() + '.tmp', ErrorText) then
    Exit;
  if not DeleteRegularFile(UserSettingsPath(), ErrorText) then
    Exit;
  if not DeleteRegularFile(UserSettingsPath() + '.tmp', ErrorText) then
    Exit;
  if not DeleteRegularFile(AiSecretsPath(), ErrorText) then
    Exit;
  if not DeleteRegularFile(AiSecretsPath() + '.tmp', ErrorText) then
    Exit;
  Result := True;
end;

function CommandLineHasSwitch(const Switch: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Switch) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

// The form height must be known before the form exists, so wrap the text on a throwaway form.
procedure MeasureRetentionText(const Instruction, Body: String; ContentWidth: Integer;
  var TitleHeight, BodyHeight: Integer);
var
  Form: TSetupForm;
  Title: TNewStaticText;
  Details: TNewStaticText;
begin
  Form := CreateCustomForm(ContentWidth, ScaleY(10), True, True);
  try
    Title := TNewStaticText.Create(Form);
    Title.Parent := Form;
    Title.Width := ContentWidth;
    Title.WordWrap := True;
    Title.Font.Style := [fsBold];
    Title.Caption := Instruction;
    Title.AdjustHeight;
    TitleHeight := Title.Height;

    Details := TNewStaticText.Create(Form);
    Details.Parent := Form;
    Details.Width := ContentWidth;
    Details.WordWrap := True;
    Details.Caption := Body;
    Details.AdjustHeight;
    BodyHeight := Details.Height;
  finally
    Form.Free();
  end;
end;

var
  RetentionForm: TSetupForm;
  RetentionDeleteButton: TNewButton;
  RetentionKeepButton: TNewButton;
  RetentionDeleteWarning: String;
  RetentionDeleteConfirmed: Boolean;

procedure RetentionDeleteClick(Sender: TObject);
begin
  if SuppressibleMsgBox(
      FmtMessage(CustomMessage('Retention_DeleteConfirm'), [RetentionDeleteWarning]),
      mbConfirmation, MB_YESNO, IDNO) = IDYES then
  begin
    RetentionDeleteConfirmed := True;
    RetentionForm.Close;
  end;
end;

procedure RetentionKeyDown(Sender: TObject; var Key: Word; Shift: TShiftState);
begin
  // Enter and Esc keep, unless the delete button explicitly has focus.
  if ((Key = 13) and (RetentionForm.ActiveControl <> RetentionDeleteButton)) or (Key = 27) then
  begin
    Key := 0;
    RetentionForm.Close;
  end;
end;

// Keeping is the safe answer, so it is the rightmost button and the accent-coloured one.
function AskKeepExistingData(const Instruction, Body, DeleteWarning: String): Boolean;
var
  Title: TNewStaticText;
  Details: TNewStaticText;
  FormWidth, ContentLeft, ContentWidth: Integer;
  TitleHeight, BodyHeight, ButtonTop, ButtonWidth, ButtonHeight: Integer;
begin
  // An unattended install must never block on this prompt.
  if WizardSilent and CommandLineHasSwitch('/SUPPRESSMSGBOXES') then
  begin
    Result := True;
    Exit;
  end;

  FormWidth := ScaleX(560);
  ContentLeft := ScaleX(24);
  ContentWidth := FormWidth - (2 * ContentLeft);
  MeasureRetentionText(Instruction, Body, ContentWidth, TitleHeight, BodyHeight);
  ButtonTop := ScaleY(22) + TitleHeight + ScaleY(14) + BodyHeight + ScaleY(24);
  ButtonHeight := ScaleY(25);

  RetentionForm := CreateCustomForm(FormWidth, ButtonTop + ButtonHeight + ScaleY(22), True, True);
  try
    RetentionDeleteWarning := DeleteWarning;
    RetentionDeleteConfirmed := False;
    RetentionForm.Caption := '{#AppName}';
    RetentionForm.KeyPreview := True;
    RetentionForm.OnKeyDown := @RetentionKeyDown;

    Title := TNewStaticText.Create(RetentionForm);
    Title.Parent := RetentionForm;
    Title.Left := ContentLeft;
    Title.Top := ScaleY(22);
    Title.Width := ContentWidth;
    Title.WordWrap := True;
    Title.Font.Style := [fsBold];
    Title.Caption := Instruction;
    Title.AdjustHeight;

    Details := TNewStaticText.Create(RetentionForm);
    Details.Parent := RetentionForm;
    Details.Left := ContentLeft;
    Details.Top := Title.Top + Title.Height + ScaleY(14);
    Details.Width := ContentWidth;
    Details.WordWrap := True;
    Details.Caption := Body;
    Details.AdjustHeight;

    RetentionDeleteButton := TNewButton.Create(RetentionForm);
    RetentionDeleteButton.Parent := RetentionForm;
    RetentionDeleteButton.Caption := CustomMessage('Retention_DeleteButton');
    RetentionDeleteButton.ModalResult := mrNone;
    RetentionDeleteButton.Default := False;
    RetentionDeleteButton.OnClick := @RetentionDeleteClick;

    ButtonWidth := RetentionForm.CalculateButtonWidth([
      CustomMessage('Retention_DeleteButton'), CustomMessage('Retention_KeepButton')]);
    // Translated captions can be wider than the English ones; widen the form so both buttons fit.
    if (2 * ContentLeft) + (2 * ButtonWidth) + ScaleX(8) > RetentionForm.ClientWidth then
      RetentionForm.ClientWidth := (2 * ContentLeft) + (2 * ButtonWidth) + ScaleX(8);

    // Native dark mode paints the default/focused button blue. Keep is intentionally primary.
    RetentionKeepButton := TNewButton.Create(RetentionForm);
    RetentionKeepButton.Parent := RetentionForm;
    RetentionKeepButton.Caption := CustomMessage('Retention_KeepButton');
    RetentionKeepButton.ModalResult := mrOk;
    RetentionKeepButton.Default := True;
    RetentionKeepButton.Width := ButtonWidth;
    RetentionKeepButton.Height := ButtonHeight;
    RetentionKeepButton.Top := ButtonTop;
    RetentionKeepButton.Left := RetentionForm.ClientWidth - ContentLeft - ButtonWidth;

    RetentionDeleteButton.Width := ButtonWidth;
    RetentionDeleteButton.Height := ButtonHeight;
    RetentionDeleteButton.Top := RetentionKeepButton.Top;
    RetentionDeleteButton.Left := RetentionKeepButton.Left - ScaleX(8) - ButtonWidth;

    RetentionForm.ActiveControl := RetentionKeepButton;

    // Esc, Keep, and the title-bar X leave the explicit delete-confirmed flag false.
    RetentionForm.ShowModal();
    Result := not RetentionDeleteConfirmed;
  finally
    RetentionForm.Free();
  end;
end;

function InitializeSetup(): Boolean;
begin
  if DirExists(DataPath()) and IsReparsePoint(DataPath()) then
  begin
    SuppressibleMsgBox(
      FmtMessage(CustomMessage('Error_DataDirectoryReparsePointAtStart'), [DataPath()]),
      mbCriticalError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;

  UseExistingSettings := True;
  if FileExists(SettingsPath()) or FileExists(UserSettingsPath()) or FileExists(AiSecretsPath()) then
    UseExistingSettings :=
      AskKeepExistingData(
        CustomMessage('Settings_PromptTitle'),
        CustomMessage('Settings_PromptBody'),
        CustomMessage('Settings_DeleteWarning'));

  KeepExistingDatabase := True;
  if FileExists(DatabasePath()) then
    KeepExistingDatabase :=
      AskKeepExistingData(
        CustomMessage('Database_PromptTitle'),
        FmtMessage(CustomMessage('Database_PromptBody'), [DescribeExistingDatabase()]),
        CustomMessage('Database_DeleteWarning'));
  Result := True;
end;

function InitializeUninstall(): Boolean;
var
  ErrorText: String;
begin
  KeepSettingsAfterUninstall := True;
  if FileExists(SettingsPath()) or FileExists(UserSettingsPath()) or FileExists(AiSecretsPath()) then
    KeepSettingsAfterUninstall :=
      SuppressibleMsgBox(
        CustomMessage('Uninstall_KeepSettingsPrompt'),
        mbConfirmation, MB_YESNO, IDYES) = IDYES;
  if not StopInstalledTray(ErrorText) then
  begin
    SuppressibleMsgBox(ErrorText, mbCriticalError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
  Result := True;
end;

// Stop and remove any prior install of the service and tray so their files unlock before copy.
function ServiceExists(): Boolean;
var
  rc: Integer;
begin
  // sc.exe returns 1060 (ERROR_SERVICE_DOES_NOT_EXIST) once the registration is really gone.
  Result := False;
  if Exec(ExpandConstant('{sys}\sc.exe'), 'query {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, rc) then
    Result := rc <> 1060;
end;

function WaitForServiceRemoval(TimeoutMs: Integer): Boolean;
var
  Waited: Integer;
begin
  Waited := 0;
  while (Waited < TimeoutMs) and ServiceExists() do
  begin
    Sleep(500);
    Waited := Waited + 500;
  end;
  Result := not ServiceExists();
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  rc: Integer;
begin
  Result := '';
  BeginInstallPreparation;
  try
    SetInstallPreparationStatus(CustomMessage('Status_ValidatingTarget'), ExpandConstant('{app}'));
    if not ValidateInstallDirectory(Result) then
      Exit;
    CompleteInstallPreparationStep;

    if not ConfirmRunningInstancesCanClose(Result) then
      Exit;

    SetInstallPreparationStatus(CustomMessage('Status_ClosingTray'), '');
    if not StopInstalledTray(Result) then
      Exit;
    CompleteInstallPreparationStep;

    SetInstallPreparationStatus(CustomMessage('Status_StoppingService'), '');
    if ServiceExists() then
      Exec(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, rc);
    CompleteInstallPreparationStep;

    SetInstallPreparationStatus(CustomMessage('Status_WaitingForServiceStop'), '');
    Sleep(1500);
    CompleteInstallPreparationStep;

    SetInstallPreparationStatus(CustomMessage('Status_RemovingService'), '');
    if ServiceExists() then
      Exec(ExpandConstant('{sys}\sc.exe'), 'delete {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, rc);
    CompleteInstallPreparationStep;

    SetInstallPreparationStatus(CustomMessage('Status_WaitingForServiceRemoval'), '');
    if not WaitForServiceRemoval(30000) then
    begin
      Result := FmtMessage(CustomMessage('Error_UnregisterService'), ['{#ServiceDisplay}']);
      Exit;
    end;
    CompleteInstallPreparationStep;

    // Every installed instance is now stopped and unregistered. [Files] copying has not begun.
    if not SecureApplicationDirectory(Result) then
      Exit;
    if not SecureDataDirectory(Result) then
      Exit;

    SetInstallPreparationStatus(CustomMessage('Status_ApplyingSettingsChoice'), '');
    if not UseExistingSettings then
    begin
      if not DeleteSelectedSettings(Result) then
        Exit;
    end;
    CompleteInstallPreparationStep;

    SetInstallPreparationStatus(CustomMessage('Status_ApplyingDatabaseChoice'), '');
    if not KeepExistingDatabase then
    begin
      if not ArchiveExistingDatabase(Result) then
        Exit;
    end;
    CompleteInstallPreparationStep;
  finally
    FinishInstallPreparation;
  end;
  if Result <> '' then
  begin
    Exit;
  end;
end;

// [Run] re-registers the service; confirm it actually came back rather than failing silently.
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssDone) and (not ServiceExists()) then
    MsgBox(
      FmtMessage(CustomMessage('Error_ServiceNotRegistered'), ['{#ServiceDisplay}',
        'sc create {#ServiceName} binPath= "' + ExpandConstant('{app}\service\{#ServiceExe}') +
        '" start= auto obj= LocalSystem']), mbError, MB_OK);
end;

// Setup unregisters the old service before copying files. If the install then aborts (a locked
// file, for example), re-register whatever service binary is still on disk so the machine is not
// left without a collector.
procedure DeinitializeSetup();
var
  ServicePath: String;
  rc: Integer;
begin
  ServicePath := ExpandConstant('{app}\service\{#ServiceExe}');
  if ServiceExists() or (not FileExists(ServicePath)) then
    Exit;

  Exec(ExpandConstant('{sys}\sc.exe'),
    'create {#ServiceName} binPath= "' + ServicePath + '" start= auto obj= LocalSystem DisplayName= "{#ServiceDisplay}"',
    '', SW_HIDE, ewWaitUntilTerminated, rc);
  Exec(ExpandConstant('{sys}\sc.exe'), 'start {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, rc);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ErrorText: String;
begin
  if (CurUninstallStep = usPostUninstall) and (not KeepSettingsAfterUninstall) then
  begin
    if not DeleteSelectedSettings(ErrorText) then
      MsgBox(FmtMessage(CustomMessage('Uninstall_RemoveSettingsFailed'), [ErrorText]), mbError, MB_OK);
  end;
end;
