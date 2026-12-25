using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DiskActivityMonitor.Tests;

public sealed class InstallerScriptTests
{
    // Mirrors the [CustomMessages] section of Inno Setup 6.5's Default.isl. Every wizard messages
    // file (compiler:Languages\*.isl and the installer\Languages placeholders) defines them.
    private static readonly string[] InnoBuiltInCustomMessages =
    [
        "NameAndVersion", "AdditionalIcons", "CreateDesktopIcon", "CreateQuickLaunchIcon",
        "ProgramOnTheWeb", "UninstallProgram", "LaunchProgram", "AssocFileExtension",
        "AssocingFileExtension", "AutoStartProgramGroupDescription", "AutoStartProgram",
        "AddonHostProgramNotFound"
    ];

    // [Languages] Name and the code used in Languages\DiskActivityMonitor.<code>.isl, in script order.
    private static readonly (string Name, string Code)[] InstallerLanguages =
    [
        ("english", "en"), ("chinesesimplified", "zh-Hans"), ("hindi", "hi"), ("spanish", "es"),
        ("arabic", "ar"), ("french", "fr"), ("bengali", "bn"), ("portuguese", "pt"),
        ("russian", "ru"), ("indonesian", "id")
    ];

    [Fact]
    public void BuildInstallersLaunchNoPush_BuildsAllPreservesVersionAndLaunchesFreshX64Installer()
    {
        string wrapper = ReadScript("scripts", "build-installers-launch-nopush.ps1");

        Assert.Contains("$canonicalScript = Join-Path $PSScriptRoot 'build-all-installers.ps1'", wrapper);
        Assert.Contains("Variant = @('all')", wrapper);
        Assert.Contains("$buildArgs['Version'] = $Version", wrapper);
        Assert.Contains("& $canonicalScript @buildArgs", wrapper);
        Assert.Contains("$buildStartedUtc = [DateTime]::UtcNow", wrapper);
        Assert.Contains("DiskActivityMonitor-Setup-*-x64.exe", wrapper);
        Assert.Contains("Start-Process -FilePath $x64Installer.FullName", wrapper);
        Assert.DoesNotContain("$buildArgs['Commit']", wrapper);
        Assert.DoesNotContain("$buildArgs['Push']", wrapper);
        Assert.DoesNotContain("git commit", wrapper);
        Assert.DoesNotContain("git push", wrapper);
        Assert.DoesNotContain("Build + 1", wrapper);
    }

    [Fact]
    public void CanonicalScript_RemainsBuildAllInstallers()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("Canonical installer workflow for Disk Activity Monitor.", canonical);
        Assert.Contains("installer\\build-installer.ps1", canonical);
        Assert.Contains("Invoke-DamFocusedPendingCommits", canonical);
    }

    [Fact]
    public void CanonicalScript_BuildsSolutionThenRunsFullSuiteBeforeInstallerOrGitWork()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("& dotnet build $solutionPath -c $Configuration --nologo", canonical);
        Assert.Contains("& dotnet test $testProject -c $Configuration --no-build --nologo", canonical);
        Assert.DoesNotContain("--filter", canonical);
        Assert.Contains("Full test suite failed", canonical);

        int preflight = canonical.IndexOf("Invoke-BuildAndTestPreflight", StringComparison.Ordinal);
        int executionSetup = canonical.IndexOf("$gh = $null", preflight, StringComparison.Ordinal);
        int commitPlanning = canonical.IndexOf("Invoke-DamFocusedPendingCommits -RepoRoot $repoRoot", StringComparison.Ordinal);
        int installerBuild = canonical.IndexOf("& $buildInstaller -Runtime", StringComparison.Ordinal);
        Assert.True(preflight >= 0, "The build/test preflight invocation was not found before execution setup.");
        Assert.True(preflight < executionSetup, "Build/test preflight must run before release execution setup.");
        Assert.True(preflight < commitPlanning, "Build/test preflight must run before commit planning.");
        Assert.True(preflight < installerBuild, "Build/test preflight must run before installer compilation.");
    }

    [Fact]
    public void InstallerScript_PushDelegatesToCanonicalWorkflow()
    {
        string installer = ReadScript("installer", "build-installer.ps1");

        Assert.Contains("Delegating -Push workflow to scripts\\build-all-installers.ps1", installer);
        Assert.Contains("$canonicalScript = Join-Path $root 'scripts\\build-all-installers.ps1'", installer);
        Assert.Contains("& $canonicalScript @delegateArgs", installer);
        Assert.DoesNotContain("=== Publishing GitHub release ===", installer);
        Assert.DoesNotContain("gh release create", installer);
    }

    [Fact]
    public void CanonicalScript_UsesFailFastGitPreflightAndReviewedWholeFileAtomicPlanBeforeBuild()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");
        string helper = ReadScript("scripts", "installer-git-commits.ps1");

        Assert.Contains("Invoke-DamGitPreflight", helper);
        Assert.Contains("MERGE_HEAD", helper);
        Assert.Contains("CHERRY_PICK_HEAD", helper);
        Assert.Contains("REVERT_HEAD", helper);
        Assert.Contains("rebase-merge", helper);
        Assert.Contains("rebase-apply", helper);
        Assert.DoesNotContain("REBASE_HEAD", helper);
        Assert.Contains("Renamed/copied paths must be handled manually", helper);
        Assert.Contains("Dirty noninteractive/CI runs are blocked", helper);
        Assert.Contains("Resolve-DamCopilotExecutable", helper);
        Assert.Contains("Invoke-DamCopilotWholeFilePlanner", helper);
        Assert.Contains("Assert-DamCompleteWholeFileCommitPlan", helper);
        Assert.Contains("return $normalizedGroups.ToArray()", helper);
        Assert.Contains("Test-DamWholeFilePlanWithTemporaryIndex", helper);
        Assert.Contains("Show-DamWholeFileCommitPlan", helper);
        Assert.Contains("Invoke-DamExecuteWholeFileCommitPlan", helper);
        Assert.Contains("Apply this whole-file commit plan? [yes/abort]", helper);
        Assert.Contains("Whole-file commit plan declined; no plan was applied.", helper);
        Assert.Contains("Staged path set does not exactly match planned group paths.", helper);
        Assert.Contains("Copilot commit plan is invalid", helper);
        Assert.Contains("Copilot whole-file commit planning is unavailable", helper);
        Assert.Contains("DEFERRED: Interactive hunk workflow retained for possible future restoration", helper);
        Assert.Contains("& git --no-pager -C $RepoRoot add --patch", helper);
        Assert.DoesNotContain("Use git add --patch to stage exactly one functional group", helper);
        Assert.Contains("Invoke-DamReviewedStagedCommit", helper);
        Assert.Contains("Invoke-DamFocusedPendingCommits -RepoRoot $repoRoot -CopilotExecutable $plannerCopilotExecutable", canonical);
    }

    [Fact]
    public void CanonicalScript_UsesExplicitAllowlistForPostBuildGeneratedTrackedFiles()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");
        string helper = ReadScript("scripts", "installer-git-commits.ps1");

        Assert.Contains("Invoke-DamReleaseGeneratedCommit", canonical);
        Assert.Contains("AllowedTrackedPaths @('assets/app.ico')", canonical);
        Assert.Contains("Unexpected post-build tracked change(s)", helper);
        Assert.Contains("Staged path set does not exactly match allowlisted release-generated files", helper);
    }

    [Fact]
    public void CanonicalScript_WhatIfDescribesVersionBuildCommitAndReleaseVerificationPlan()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("WhatIf: canonical installer plan", canonical);
        Assert.Contains("preflight 1: dotnet build DiskActivityMonitor.slnx", canonical);
        Assert.Contains(@"preflight 2: dotnet test tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj", canonical);
        Assert.Contains("(full suite)", canonical);
        Assert.Contains("pre-build commit strategy", canonical);
        Assert.Contains("whole-file atomic Copilot plan", canonical);
        Assert.DoesNotContain("reviewed interactive hunk commits", canonical);
        Assert.Contains("build command: installer\\build-installer.ps1", canonical);
        Assert.Contains("release action:", canonical);
        Assert.Contains("verification plan: gh release view", canonical);
    }

    [Fact]
    public void CanonicalScript_RequiresGhAndCopilotForNewReleaseButNotPushSkipRelease()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");
        string helper = ReadScript("scripts", "installer-git-commits.ps1");

        Assert.Contains("GitHub CLI (gh) is required for -Push unless -SkipRelease is supplied.", canonical);
        Assert.Contains("gh is not authenticated", canonical);
        Assert.Contains("Resolve-CopilotCliPath", canonical);
        Assert.Contains("Assert-CopilotAuthenticated", canonical);
        Assert.Contains("if ($Push -and -not $SkipRelease)", canonical);
        Assert.Contains("& $CopilotCliPath --version", canonical);
        Assert.Contains("Invoke-DamCopilotPrompt -RepoRoot $repoRoot -CopilotExecutable $CopilotCliPath -Prompt $PromptText", canonical);
        Assert.Contains("'--no-ask-user'", helper);
        Assert.DoesNotContain("--prompt-file", canonical);
        Assert.DoesNotContain("& $CopilotCliPath auth status", canonical);
        Assert.Contains("Resolve-DamCopilotExecutable", helper);
        Assert.Contains("Get-Command copilot.exe -CommandType Application", helper);
        Assert.Contains("Native copilot.exe is required for whole-file commit planning", helper);
        Assert.Contains("RedirectStandardOutput = $true", helper);
        Assert.Contains("RedirectStandardError = $true", helper);
        Assert.Contains("StandardOutputEncoding = $utf8NoBom", helper);
        Assert.Contains("Invoke-DamCopilotPrompt -RepoRoot $RepoRoot -CopilotExecutable $CopilotExecutable -Prompt $prompt", helper);
        Assert.Contains("$maxInlineContextChars = 16000", helper);
        Assert.Contains("Planning context was truncated to stay within the Windows command-line limit", helper);
        Assert.Contains("return Resolve-DamCopilotExecutable -ProvidedPath $ProvidedPath", canonical);
        Assert.Contains("if ([string]::IsNullOrWhiteSpace($plannerCopilotExecutable))", canonical);
    }

    [Fact]
    public void CopilotResolver_PrefersNativeExecutableOverPowerShellShim()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "dam_copilot_resolver_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);

        try
        {
            string shimPath = Path.Combine(tempDirectory, "copilot.ps1");
            string executablePath = Path.Combine(tempDirectory, "copilot.exe");
            File.WriteAllText(shimPath, "throw 'The shim must not run.'");
            File.WriteAllBytes(executablePath, []);

            string helperPath = ReadScriptPath("scripts", "installer-git-commits.ps1");
            string command = "$env:PATH = '" + tempDirectory.Replace("'", "''") + ";' + $env:PATH; "
                + ". '" + helperPath.Replace("'", "''") + "'; "
                + "$implicit = Resolve-DamCopilotExecutable; "
                + "$explicit = Resolve-DamCopilotExecutable -ProvidedPath '" + shimPath.Replace("'", "''") + "'; "
                + "@($implicit, $explicit) | ForEach-Object { [IO.Path]::GetFullPath($_) }";
            string encodedCommand = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));

            using Process process = new();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encodedCommand,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            process.Start();
            string stdOut = process.StandardOutput.ReadToEnd();
            string stdErr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            Assert.True(process.ExitCode == 0, stdOut + Environment.NewLine + stdErr);
            string[] resolvedPaths = stdOut.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(2, resolvedPaths.Length);
            Assert.All(resolvedPaths, path => Assert.Equal(executablePath, path, ignoreCase: true));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void CapturedProcessFallback_QuotesWindowsArguments()
    {
        string helperPath = ReadScriptPath("scripts", "installer-git-commits.ps1");
        string command = ". '" + helperPath.Replace("'", "''") + "'; "
            + "ConvertTo-DamWindowsCommandLineArgument -Argument 'alpha beta'; "
            + "ConvertTo-DamWindowsCommandLineArgument -Argument 'alpha\"beta'; "
            + "ConvertTo-DamWindowsCommandLineArgument -Argument 'alpha beta\\'";
        string encodedCommand = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(command));

        using Process process = new();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encodedCommand,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        process.Start();
        string stdOut = process.StandardOutput.ReadToEnd();
        string stdErr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0, stdOut + Environment.NewLine + stdErr);
        Assert.Equal(
            ["\"alpha beta\"", "\"alpha\\\"beta\"", "\"alpha beta\\\\\""],
            stdOut.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void CanonicalScript_InjectsSingleVersionIntoPublishOutputsAndInstallerNames()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");
        string installer = ReadScript("installer", "build-installer.ps1");

        Assert.Contains("-Version $resolvedVersion", canonical);
        Assert.Contains("DiskActivityMonitor-Setup-$resolvedVersion-", canonical);
        Assert.Contains("-p:Version=$Version", installer);
        Assert.Contains("-p:InformationalVersion=$Version", installer);
        Assert.Contains("-p:FileVersion=$fileVersion", installer);
        Assert.Contains("$fileVersion = (($Version -split '[-+]')[0] + '.0')", installer);
    }

    [Fact]
    public void CanonicalScript_ValidatesExactExpectedAssetsAndFreshnessWithoutWildcardRediscovery()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("$buildStartUtc = [DateTime]::UtcNow", canonical);
        Assert.Contains("$installerPath = Join-Path $installerOutput", canonical);
        Assert.Contains("Expected installer was not produced", canonical);
        Assert.Contains("Expected installer is empty", canonical);
        Assert.Contains("Expected installer is not fresh for this invocation", canonical);
        Assert.Contains("InstallerFile = $fileInfo", canonical);
    }

    [Fact]
    public void CanonicalScript_GeneratesComprehensiveCopilotNotesAndDeterministicSections()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("New-ReleaseNotesFromCopilot", canonical);
        Assert.Contains("$previousCommitRef = \"$PreviousTag^{commit}\"", canonical);
        Assert.Contains("fetch --no-tags origin \"${tagRef}:${tagRef}\"", canonical);
        Assert.Contains("Could not fetch previous published release tag", canonical);
        Assert.Contains("## What's changed", canonical);
        Assert.Contains("## Installation", canonical);
        Assert.Contains("Set-MarkedSection", canonical);
        Assert.Contains("DAM_ASSETS", canonical);
        Assert.Contains("DAM_VALIDATION", canonical);
        Assert.Contains("DAM_CHANGELOG", canonical);
        Assert.Contains("Build-DeterministicReleaseBody", canonical);
    }

    [Fact]
    public void CanonicalScript_ProtectsTagTargetOnRefreshAndVerifiesLiveReleaseStateAssetsAndDigest()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");

        Assert.Contains("Get-RemoteReleaseTagTarget", canonical);
        Assert.Contains("Refusing --clobber refresh", canonical);
        Assert.Contains("release upload $tag @($releaseAssets.FullName) --clobber", canonical);
        Assert.Contains("Assert-ReleaseMatchesBuild", canonical);
        Assert.Contains("isPrerelease", canonical);
        Assert.Contains("expected exactly one asset", canonical);
        Assert.Contains("SHA-256 mismatch", canonical);
        Assert.Contains("Write-Host ([string]$release.url)", canonical);
    }

    [Fact]
    public void Scripts_ParseCleanlyUnderWindowsPowerShellParser()
    {
        AssertParsesWithWindowsPowerShell(ReadScriptPath("scripts", "installer-git-commits.ps1"));
        AssertParsesWithWindowsPowerShell(ReadScriptPath("scripts", "build-all-installers.ps1"));
        AssertParsesWithWindowsPowerShell(ReadScriptPath("scripts", "build-installers-launch-nopush.ps1"));
        AssertParsesWithWindowsPowerShell(ReadScriptPath("installer", "build-installer.ps1"));
    }

    [Fact]
    public void Scripts_UseExplicitGitNoPagerAndAvoidBareGitInvocationPatterns()
    {
        string canonical = ReadScript("scripts", "build-all-installers.ps1");
        string helper = ReadScript("scripts", "installer-git-commits.ps1");

        string stripDeferred = @"<#[\s\S]*?#>";
        string canonicalActive = System.Text.RegularExpressions.Regex.Replace(canonical, stripDeferred, string.Empty);
        string helperActive = System.Text.RegularExpressions.Regex.Replace(helper, stripDeferred, string.Empty);

        Assert.DoesNotMatch(@"(?m)(?<![#\w-])&?\s*git\s+-C\s+", canonicalActive);
        Assert.DoesNotMatch(@"(?m)(?<![#\w-])&?\s*git\s+-C\s+", helperActive);
        Assert.DoesNotMatch(@"(?m)&\s*git\s+@(?![^\r\n]*--no-pager)", canonicalActive);
        Assert.DoesNotMatch(@"(?m)&\s*git\s+@(?![^\r\n]*--no-pager)", helperActive);

        Assert.Contains("git --no-pager -C $RepoRoot log", canonical);
        Assert.Contains("git --no-pager -C $repoRoot push", canonical);
        Assert.Contains("git --no-pager -C $RepoRoot diff --stat", canonical);
        Assert.Contains("git --no-pager -C $RepoRoot commit", helper);
    }

    [Fact]
    public void FreshSettings_IncludeDpapiProtectedAiSecrets()
    {
        string script = ReadInstallerScript();
        IReadOnlyDictionary<string, string> messages = ReadEnglishMessages();

        Assert.Contains("function AiSecretsPath(): String;", script);
        Assert.Contains("FileExists(AiSecretsPath())", script);
        Assert.Contains("DeleteRegularFile(AiSecretsPath(), ErrorText)", script);
        Assert.Contains("DeleteRegularFile(AiSecretsPath() + '.tmp', ErrorText)", script);
        Assert.Contains("CustomMessage('Settings_PromptBody')", script);
        Assert.Contains("remove saved API credentials", messages["Settings_PromptBody"]);
    }

    [Fact]
    public void RetentionPrompts_LabelButtonsWithKeepOnTheRight()
    {
        string script = ReadInstallerScript();
        IReadOnlyDictionary<string, string> messages = ReadEnglishMessages();

        // Task dialogs render custom labels as stacked command links, so a custom form is used
        // to get ordinary push buttons side by side.
        Assert.DoesNotContain("SuppressibleTaskDialogMsgBox(", script);
        Assert.Contains("function AskKeepExistingData(const Instruction, Body, DeleteWarning: String): Boolean;", script);
        Assert.Contains("CreateCustomForm(FormWidth,", script);

        Assert.Contains("DeleteButton.Caption := CustomMessage('Retention_DeleteButton');", script);
        Assert.Contains("KeepButton.Caption := CustomMessage('Retention_KeepButton');", script);
        Assert.Equal("&Delete existing data", messages["Retention_DeleteButton"]);
        Assert.Equal("Keep existing data", messages["Retention_KeepButton"]);

        // Native dark mode paints the real default/focused Keep button blue.
        Assert.Contains("RetentionKeepButton := TNewButton.Create(RetentionForm);", script);
        Assert.Contains("RetentionKeepButton.ModalResult := mrOk;", script);
        Assert.Contains("RetentionKeepButton.Default := True;", script);
        Assert.Contains("RetentionForm.ActiveControl := RetentionKeepButton;", script);
        Assert.DoesNotContain("RetentionKeepPanel", script);
        Assert.DoesNotContain("KeepButtonColor", script);

        // Same row, with delete placed to the left of keep, so keep is the rightmost button.
        Assert.Contains("RetentionKeepButton.Left := RetentionForm.ClientWidth - ContentLeft - ButtonWidth;", script);
        Assert.Contains("RetentionDeleteButton.Left := RetentionKeepButton.Left - ScaleX(8) - ButtonWidth;", script);
        Assert.Contains("RetentionDeleteButton.Top := RetentionKeepButton.Top;", script);

        // Delete is neutral and cannot close the form until its warning is confirmed.
        Assert.Contains("RetentionDeleteButton.ModalResult := mrNone;", script);
        Assert.Contains("RetentionDeleteButton.Default := False;", script);
        Assert.Contains("RetentionDeleteButton.OnClick := @RetentionDeleteClick;", script);
        Assert.Contains("procedure RetentionDeleteClick(Sender: TObject);", script);
        Assert.Contains("RetentionDeleteConfirmed := True;", script);
        Assert.Contains("RetentionForm.Close;", script);
        Assert.Contains("RetentionForm.OnKeyDown := @RetentionKeyDown;", script);
        Assert.Contains("RetentionForm.ShowModal();", script);
        Assert.Contains("Result := not RetentionDeleteConfirmed;", script);

        Assert.Contains("FmtMessage(CustomMessage('Retention_DeleteConfirm'), [RetentionDeleteWarning])", script);
        Assert.Equal("%1%n%nAre you sure you want to continue?", messages["Retention_DeleteConfirm"]);
        Assert.Contains("CustomMessage('Settings_DeleteWarning')", script);
        Assert.Equal(
            "This deletes the existing machine settings, current-account preferences, and saved API credentials. Monitoring history is not deleted.",
            messages["Settings_DeleteWarning"]);
        Assert.Contains("CustomMessage('Database_DeleteWarning')", script);
        Assert.StartsWith("This replaces the active monitoring database with a new, empty database.", messages["Database_DeleteWarning"]);
        Assert.EndsWith("setup does not erase it.", messages["Database_DeleteWarning"]);

        // Suppressed unattended installs must keep rather than block on a modal form.
        Assert.Contains("WizardSilent and CommandLineHasSwitch('/SUPPRESSMSGBOXES')", script);

        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(
            script, @"      AskKeepExistingData\(").Count);
        Assert.Contains("UseExistingSettings :=", script);
        Assert.Contains("KeepExistingDatabase :=", script);
    }

    [Fact]
    public void ExistingDatabase_PromptsWithDetailsAndDefaultsToKeeping()
    {
        string script = ReadInstallerScript();
        IReadOnlyDictionary<string, string> messages = ReadEnglishMessages();

        Assert.Contains("function DatabasePath(): String;", script);
        Assert.Contains("'diskactivity.db'", script);
        Assert.Contains("CustomMessage('Database_PromptTitle')", script);
        Assert.Equal("A monitoring database from a previous installation was found", messages["Database_PromptTitle"]);
        Assert.Contains("FmtMessage(CustomMessage('Database_PromptBody'), [DescribeExistingDatabase()])", script);
        Assert.StartsWith("%1%n%nKeep existing data continues adding to this history", messages["Database_PromptBody"]);

        // The prompt must state size and both dates, and default to keeping the history.
        Assert.Contains("FmtMessage(CustomMessage('Database_Size'), [FormatByteSize(Size)])", script);
        Assert.Contains("FmtMessage(CustomMessage('Database_CollectingSince'), [Created])", script);
        Assert.Contains("FmtMessage(CustomMessage('Database_LastUpdated'), [Updated])", script);
        Assert.Equal("Size: %1", messages["Database_Size"]);
        Assert.Equal("Collecting since: %1", messages["Database_CollectingSince"]);
        Assert.Equal("Last updated: %1", messages["Database_LastUpdated"]);
        Assert.Equal("%1 bytes", messages["Database_ByteCount"]);
        Assert.Contains("KeepExistingDatabase :=", script);

        // Replacing history archives the old database instead of deleting it, journals included.
        Assert.Contains("function ArchiveExistingDatabase(var ErrorText: String): Boolean;", script);
        Assert.Contains("'diskactivity-replaced-'", script);
        Assert.Contains("RenameFile(DatabasePath(), ArchiveBase + '.db')", script);
        Assert.Contains("DatabasePath() + '-wal'", script);
        Assert.Contains("DatabasePath() + '-shm'", script);
        Assert.DoesNotContain("DeleteFile(DatabasePath())", script);

        // The choice is applied only after the collector and tray have been stopped.
        int stopService = script.IndexOf("'stop {#ServiceName}'", StringComparison.Ordinal);
        int archive = script.IndexOf("if not ArchiveExistingDatabase(Result) then", StringComparison.Ordinal);
        Assert.True(stopService > 0 && archive > stopService);
    }

    [Fact]
    public void PrepareToInstall_ShowsProgressAndAccountsForEveryStep()    {
        string script = ReadInstallerScript();

        Assert.Contains("CreateOutputProgressPage(", script);
        Assert.Contains("BeginInstallPreparation;", script);
        Assert.Contains("try", script);
        Assert.Contains("finally\n    FinishInstallPreparation;", script.Replace("\r\n", "\n"));

        const string stepCountPrefix = "InstallPreparationStepCount = ";
        int declaration = script.IndexOf(stepCountPrefix, StringComparison.Ordinal);
        Assert.True(declaration >= 0);
        int valueStart = declaration + stepCountPrefix.Length;
        int valueEnd = script.IndexOf(';', valueStart);
        int expectedSteps = int.Parse(script[valueStart..valueEnd]);
        int completedSteps = System.Text.RegularExpressions.Regex.Matches(
            script,
            @"(?m)^\s+CompleteInstallPreparationStep;\s*$").Count;

        Assert.Equal(expectedSteps, completedSteps);
    }

    [Fact]
    public void CustomPrompts_WidenToFitTranslatedButtons()
    {
        string script = ReadInstallerScript().Replace("\r\n", "\n");

        // Translated captions can be far wider than English ones, so the button width is measured
        // before the form's text is laid out, and the form grows to fit the buttons and the text.
        int running = script.IndexOf("function ShowRunningInstancesPrompt(): Integer;", StringComparison.Ordinal);
        Assert.True(running >= 0);
        string prompt = script[running..script.IndexOf("\nend;\n", running, StringComparison.Ordinal)];
        Assert.True(prompt.IndexOf("CalculateButtonWidth(", StringComparison.Ordinal)
            < prompt.IndexOf("Title := TNewStaticText.Create", StringComparison.Ordinal));
        Assert.Contains("PromptForm.ClientWidth := (2 * ContentLeft) + (3 * ButtonWidth) + (2 * ScaleX(8));", prompt);
        Assert.Contains("ContentWidth := PromptForm.ClientWidth - (2 * ContentLeft);", prompt);
        Assert.Contains("PromptForm.ClientHeight := Details.Top + Details.Height", prompt);

        Assert.Contains("RetentionForm.ClientWidth := (2 * ContentLeft) + (2 * ButtonWidth) + ScaleX(8);", script);
    }

    [Fact]
    public void PrepareToInstall_InformsUserAndStopsRunningInstancesBeforeFilePreparation()
    {
        string script = ReadInstallerScript();
        IReadOnlyDictionary<string, string> messages = ReadEnglishMessages();

        Assert.Contains("function GetInstalledInstancesRunning(var Running: Boolean; var ErrorText: String): Boolean;", script);
        Assert.Contains("Get-CimInstance Win32_Process", script);
        Assert.Contains("[string]::Equals([IO.Path]::GetFullPath($_.ExecutablePath), $target", script);
        Assert.Contains("Get-Service -Name ", script);
        Assert.Contains("$service.Status -ne ''Stopped''", script);

        Assert.Contains("Title.Caption := CustomMessage('Running_Title');", script);
        Assert.Equal("Disk Activity Monitor must close before setup continues", messages["Running_Title"]);
        Assert.Contains("Details.Caption := CustomMessage('Running_Details');", script);
        Assert.Contains("before setup writes the new application files", messages["Running_Details"]);
        Assert.Contains("AutomaticButton.Caption := CustomMessage('Running_AutomaticButton');", script);
        Assert.Equal("Close automatically and continue", messages["Running_AutomaticButton"]);
        Assert.Contains("ManualButton.Caption := CustomMessage('Running_ManualButton');", script);
        Assert.Equal("I've closed them - continue", messages["Running_ManualButton"]);
        Assert.Contains("CancelButton.Caption := SetupMessage(msgButtonCancel);", script);
        Assert.Contains("MsgBox(CustomMessage('Running_StillRunning'), mbInformation, MB_OK);", script);
        Assert.StartsWith("Disk Activity Monitor is still running.", messages["Running_StillRunning"]);
        Assert.Contains("if WizardSilent then", script);

        int confirm = script.IndexOf("if not ConfirmRunningInstancesCanClose(Result) then", StringComparison.Ordinal);
        int stopTray = script.IndexOf("SetInstallPreparationStatus(CustomMessage('Status_ClosingTray')", confirm, StringComparison.Ordinal);
        int stopService = script.IndexOf("'stop {#ServiceName}'", stopTray, StringComparison.Ordinal);
        int secureApp = script.IndexOf("if not SecureApplicationDirectory(Result) then", stopService, StringComparison.Ordinal);
        int secureData = script.IndexOf("if not SecureDataDirectory(Result) then", secureApp, StringComparison.Ordinal);

        Assert.True(confirm > 0 && stopTray > confirm);
        Assert.True(stopService > stopTray);
        Assert.True(secureApp > stopService);
        Assert.True(secureData > secureApp);
        Assert.Contains("Every installed instance is now stopped and unregistered. [Files] copying has not begun.", script);
    }

    [Fact]
    public void Installer_UsesNativeDarkThemeAndDiskActivityMonitorArtworkOnEveryPage()
    {
        string script = ReadInstallerScript();
        string iconScript = ReadScript("scripts", "make-icon.ps1");

        Assert.Contains("WizardStyle=modern dark includetitlebar hidebevels", script);
        Assert.Contains("WizardImageFile=assets\\wizard-dark.png", script);
        Assert.Contains("WizardSmallImageFile=assets\\wizard-small-dark.png", script);
        Assert.Contains("SetupIconFile=..\\assets\\app.ico", script);
        Assert.Contains("Save-WizardAssets -GlyphPng $frames[-1]", iconScript);
        Assert.Contains("wizard-dark.png", iconScript);
        Assert.Contains("wizard-small-dark.png", iconScript);
        Assert.Contains("$graphics.Clear([System.Drawing.Color]::Transparent)", iconScript);
        Assert.Contains("Get-AlphaBounds -Bitmap $glyphBitmap", iconScript);
        Assert.DoesNotContain("$graphics.Clear($panel)", iconScript);
    }

    [Fact]
    public void Installer_UsesMachineWideSingleInstanceMutex()
    {
        string script = ReadInstallerScript();

        Assert.Contains("SetupMutex=Global\\DiskActivityMonitor.Setup.SingleInstance", script);
    }

    [Fact]
    public void InstallerScript_UsesOnlyDefinedCustomMessagesAndEveryEnglishKey()
    {
        string script = ReadInstallerScript();
        IReadOnlyDictionary<string, string> english = ReadEnglishMessages();
        HashSet<string> used = new(StringComparer.Ordinal);

        Assert.Empty(english.Keys.Intersect(InnoBuiltInCustomMessages, StringComparer.Ordinal));

        // {cm:Key} in sections; a reference without ",arg" must not leave %1 in the displayed text.
        foreach (Match match in Regex.Matches(script, @"\{cm:(\w+)(,?)"))
        {
            string key = match.Groups[1].Value;
            used.Add(key);
            Assert.True(english.ContainsKey(key) || InnoBuiltInCustomMessages.Contains(key),
                "{cm:" + key + "} is not defined in DiskActivityMonitor.en.isl or Inno's Default.isl.");
            if (match.Groups[2].Value.Length == 0 && english.TryGetValue(key, out string? text))
                Assert.False(Regex.IsMatch(text, "%[1-9]"), "{cm:" + key + "} needs arguments for: " + text);
        }

        // CustomMessage('Key') in [Code]; messages with placeholders must go through FmtMessage.
        foreach (Match match in Regex.Matches(script, @"(FmtMessage\()?CustomMessage\('(\w+)'\)"))
        {
            string key = match.Groups[2].Value;
            used.Add(key);
            Assert.True(english.ContainsKey(key) || InnoBuiltInCustomMessages.Contains(key),
                "CustomMessage('" + key + "') is not defined in DiskActivityMonitor.en.isl or Inno's Default.isl.");
            if (!match.Groups[1].Success && english.TryGetValue(key, out string? text))
                Assert.False(Regex.IsMatch(text, "%[1-9]"), "CustomMessage('" + key + "') needs FmtMessage for: " + text);
        }

        Assert.Empty(english.Keys.Except(used, StringComparer.Ordinal));
    }

    [Fact]
    public void LanguageCustomMessageFiles_DefineEnglishKeysWithSamePlaceholders()
    {
        IReadOnlyDictionary<string, string> english = ReadEnglishMessages();
        Assert.NotEmpty(english);

        // Translators only see the .isl file, so every English key carries a comment line above it.
        string[] englishLines = File.ReadAllLines(ReadScriptPath("installer", "Languages", "DiskActivityMonitor.en.isl"));
        foreach (string key in english.Keys)
        {
            int line = Array.FindIndex(englishLines, text => text.StartsWith(key + "=", StringComparison.Ordinal));
            Assert.True(line > 0 && englishLines[line - 1].StartsWith(';'), key + " needs a translator comment line above it.");
        }

        foreach (var (_, code) in InstallerLanguages)
        {
            IReadOnlyDictionary<string, string> messages = ReadCustomMessages(
                ReadScriptPath("installer", "Languages", "DiskActivityMonitor." + code + ".isl"));

            Assert.Equal(english.Keys.Order(StringComparer.Ordinal), messages.Keys.Order(StringComparer.Ordinal));
            foreach ((string key, string text) in english)
                Assert.True(Placeholders(text) == Placeholders(messages[key]),
                    code + ": " + key + " must use the placeholders " + Placeholders(text));
        }
    }

    [Fact]
    public void InstallerLanguages_ListTenLanguagesWhoseLocalFilesExistWithUtf8Bom()
    {
        string script = ReadInstallerScript();

        Assert.Contains("ShowLanguageDialog=auto", script);
        Assert.DoesNotContain("LanguageDetectionMethod=", script);

        MatchCollection entries = Regex.Matches(
            ReadSection(script, "Languages"),
            @"(?m)^Name:\s*""(?<name>[^""]+)"";\s*MessagesFile:\s*""(?<files>[^""]+)""\s*$");
        Assert.Equal(InstallerLanguages.Select(language => language.Name), entries.Select(entry => entry.Groups["name"].Value));

        foreach (var (entry, (_, code)) in entries.Zip(InstallerLanguages))
        {
            string[] files = entry.Groups["files"].Value.Split(',');
            Assert.Equal(2, files.Length);
            Assert.Equal(@"Languages\DiskActivityMonitor." + code + ".isl", files[1]);

            foreach (string file in files.Where(file => !file.StartsWith("compiler:", StringComparison.Ordinal)))
            {
                string path = ReadScriptPath(["installer", .. file.Split('\\')]);
                Assert.True(File.Exists(path), file + " is referenced by [Languages] but does not exist.");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                    file + " must be saved as UTF-8 with a byte order mark.");
            }
        }
    }

    [Fact]
    public void ChineseWizard_NamesAFontWithChineseCharacters()
    {
        string options = ReadSection(ReadScript("installer", "Languages", "ChineseSimplified.isl"), "LangOptions");
        Assert.Matches(@"(?m)^DialogFontName=Microsoft YaHei UI\r?$", options);
        Assert.Matches(@"(?m)^WelcomeFontName=Microsoft YaHei UI\r?$", options);
    }

    private static void AssertParsesWithWindowsPowerShell(string scriptPath)
    {
        string escapedPath = scriptPath.Replace("'", "''");
        string command = "$errors = @(); [void][System.Management.Automation.Language.Parser]::ParseFile('"
            + escapedPath
            + "', [ref]$null, [ref]$errors); if ($errors.Count -gt 0) { $errors | ForEach-Object { $_.Message }; exit 1 }";

        using Process process = new();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        process.Start();
        string stdOut = process.StandardOutput.ReadToEnd();
        string stdErr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 0,
            "PowerShell parser failed for " + scriptPath + Environment.NewLine + stdOut + Environment.NewLine + stdErr);
    }

    private static string ReadInstallerScript() => File.ReadAllText(Path.Combine(
        FindRepositoryRoot(),
        "installer",
        "DiskActivityMonitor.iss"));

    private static IReadOnlyDictionary<string, string> ReadEnglishMessages()
        => ReadCustomMessages(ReadScriptPath("installer", "Languages", "DiskActivityMonitor.en.isl"));

    private static IReadOnlyDictionary<string, string> ReadCustomMessages(string path)
    {
        Dictionary<string, string> messages = new(StringComparer.Ordinal);
        foreach (string rawLine in ReadSection(File.ReadAllText(path), "CustomMessages").Split('\n'))
        {
            string line = rawLine.TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith(';'))
                continue;

            int separator = line.IndexOf('=');
            Assert.True(separator > 0, "Malformed line in " + path + ": " + line);
            Assert.True(messages.TryAdd(line[..separator], line[(separator + 1)..]),
                "Duplicate key in " + path + ": " + line[..separator]);
        }

        return messages;
    }

    private static string ReadSection(string text, string section)
    {
        Match match = Regex.Match(text, @"(?ms)^\[" + Regex.Escape(section) + @"\]\r?$(?<body>.*?)(?=^\[|\z)");
        Assert.True(match.Success, "Section [" + section + "] was not found.");
        return match.Groups["body"].Value;
    }

    private static string Placeholders(string text) => string.Join(",",
        Regex.Matches(text, "%[1-9]").Select(match => match.Value).Distinct().Order(StringComparer.Ordinal));

    private static string ReadScript(params string[] relativePathSegments)
        => File.ReadAllText(ReadScriptPath(relativePathSegments));

    private static string ReadScriptPath(params string[] relativePathSegments)
        => Path.Combine(new[] { FindRepositoryRoot() }.Concat(relativePathSegments).ToArray());

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DiskActivityMonitor.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}