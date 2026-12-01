using System.Diagnostics;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;
using DiskActivityMonitor.Tray;

namespace DiskActivityMonitor.Tests;

public sealed class ProcessControlTests
{
    [Fact]
    public void SuspendAndResume_UseExactExecutableIdentity()
    {
        string root = Path.Combine(Path.GetTempPath(), $"dam_process_{Guid.NewGuid():N}");
        string targetDirectory = Path.Combine(root, "target");
        string otherDirectory = Path.Combine(root, "other");
        Directory.CreateDirectory(targetDirectory);
        Directory.CreateDirectory(otherDirectory);
        string executableName = $"dam-probe-{Guid.NewGuid():N}.exe";
        string targetPath = Path.Combine(targetDirectory, executableName);
        string otherPath = Path.Combine(otherDirectory, executableName);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), targetPath);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), otherPath);

        using var target = StartProbe(targetPath);
        using var other = StartProbe(otherPath);
        IReadOnlyList<ProcessControl.ProcessIdentity> suspended = [];
        try
        {
            string processName = Path.GetFileNameWithoutExtension(executableName);
            Assert.True(SpinWait.SpinUntil(
                () => ProcessControl.IsRunning(processName, targetPath),
                TimeSpan.FromSeconds(5)));

            var suspendResult = ProcessControl.Suspend(processName, targetPath);
            suspended = suspendResult.Processes;

            Assert.Equal(1, suspendResult.Matched);
            Assert.Equal(1, suspendResult.Affected);
            var identity = Assert.Single(suspended);
            Assert.Equal(target.Id, identity.ProcessId);
            Assert.Equal(Path.GetFullPath(targetPath), identity.ExecutablePath, ignoreCase: true);
            Assert.False(other.HasExited);

            var forged = identity with { CreationTimeFileTimeUtc = identity.CreationTimeFileTimeUtc + 1 };
            var forgedResult = ProcessControl.Resume([forged]);
            Assert.Equal(0, forgedResult.Affected);
            Assert.True(forgedResult.IdentityUnavailable);
            Assert.Equal(forged, Assert.Single(forgedResult.Unresolved));

            var resumeResult = ProcessControl.Resume(suspended);
            Assert.Equal(1, resumeResult.Matched);
            Assert.Equal(1, resumeResult.Affected);
            suspended = [];
        }
        finally
        {
            if (suspended.Count > 0)
                ProcessControl.Resume(suspended);
            StopProbe(target);
            StopProbe(other);
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ResumeTracked_WithoutExactIdentitiesFailsClosed()
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"dam_resume_{Guid.NewGuid():N}.db");
        try
        {
            var repo = new MonitorRepository(databasePath);
            repo.EnsureSchema();
            repo.AddSuspendedProcess("legacy", DateTime.UtcNow, null, []);

            var result = AutoSuspendManager.ResumeTracked(repo, "legacy");

            Assert.True(result.IdentityUnavailable);
            Assert.NotNull(repo.GetSuspendedProcessState("legacy"));
        }
        finally
        {
            foreach (string file in Directory.GetFiles(
                         Path.GetDirectoryName(databasePath)!,
                         Path.GetFileName(databasePath) + "*"))
                try { File.Delete(file); } catch { }
        }
    }

    [Fact]
    public void AutoSuspend_RequiresAnExactExecutablePath()
    {
        Assert.False(AutoSuspendManager.CanAutoSuspend(new AutoSuspendRule
        {
            ProcessName = "writer",
            Mode = SuspendMode.Auto,
        }));
        Assert.True(AutoSuspendManager.CanAutoSuspend(new AutoSuspendRule
        {
            ProcessName = "writer",
            ExecutablePath = @"C:\Apps\writer.exe",
            Mode = SuspendMode.Auto,
        }));
    }

    [Fact]
    public void SuspendTracked_RepeatedSuspendDoesNotNestAndOneResumeReleasesEveryInstance()
    {
        using var fixture = new TrackedProbeFixture();
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        using var first = fixture.Start();
        Process? second = null;
        try
        {
            var initial = AutoSuspendManager.SuspendTracked(
                fixture.Repo, fixture.Name, fixture.Path, now.AddMinutes(5), SuspendSource.Manual, now);
            Assert.Equal(1, initial.Affected);
            Assert.True(SpinWait.SpinUntil(() => IsSuspended(first), TimeSpan.FromSeconds(5)));

            second = fixture.Start();
            var repeat = AutoSuspendManager.SuspendTracked(
                fixture.Repo, fixture.Name, fixture.Path, now.AddMinutes(30), SuspendSource.AutoRule, now.AddMinutes(1));

            // Only the new instance is suspended; the held one is left at a single suspension.
            Assert.Equal(second.Id, Assert.Single(repeat.Processes).ProcessId);
            Assert.Equal(first.Id, Assert.Single(repeat.AlreadySuspended).ProcessId);
            var state = fixture.Repo.GetSuspendedProcessState(fixture.Name)!;
            Assert.Equal(
                new[] { first.Id, second.Id }.Order(),
                state.ProcessIdentities.Select(identity => identity.ProcessId).Order());
            Assert.Equal(now, state.SuspendedUtc);
            Assert.Equal(now.AddMinutes(30), state.ResumeAtUtc);
            Assert.Equal(SuspendSource.Manual, state.Source);

            var resumed = AutoSuspendManager.ResumeTracked(fixture.Repo, fixture.Name);

            Assert.Equal(2, resumed.Affected);
            Assert.Null(fixture.Repo.GetSuspendedProcessState(fixture.Name));
            Assert.True(SpinWait.SpinUntil(
                () => !IsSuspended(first) && !IsSuspended(second),
                TimeSpan.FromSeconds(5)));
        }
        finally
        {
            StopProbe(first);
            if (second is not null)
            {
                StopProbe(second);
                second.Dispose();
            }
        }
    }

    [Fact]
    public void SuspendTracked_ConcurrentRequestsSuspendOnce()
    {
        using var fixture = new TrackedProbeFixture();
        using var probe = fixture.Start();
        const int callers = 6;
        var results = new ProcessControl.Result[callers];
        var failures = new Exception?[callers];
        using var start = new Barrier(callers);
        var threads = Enumerable.Range(0, callers)
            .Select(index => new Thread(() =>
            {
                try
                {
                    start.SignalAndWait();
                    results[index] = AutoSuspendManager.SuspendTracked(fixture.Repo, fixture.Name, fixture.Path);
                }
                catch (Exception ex)
                {
                    failures[index] = ex;
                }
            }))
            .ToList();
        try
        {
            threads.ForEach(thread => thread.Start());
            threads.ForEach(thread => thread.Join());

            Assert.All(failures, Assert.Null);
            Assert.Equal(1, results.Sum(result => result.Affected));
            Assert.Equal(callers - 1, results.Count(result => result.AlreadySuspended.Count == 1));

            Assert.Equal(1, AutoSuspendManager.ResumeTracked(fixture.Repo, fixture.Name).Affected);
            Assert.True(SpinWait.SpinUntil(() => !IsSuspended(probe), TimeSpan.FromSeconds(5)));
        }
        finally
        {
            StopProbe(probe);
        }
    }

    [Fact]
    public void SuspendTracked_StartsAFreshRecordOnceEveryHeldProcessIsGone()
    {
        using var fixture = new TrackedProbeFixture();
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        var probe = fixture.Start();
        ProcessControl.ProcessIdentity live;
        try
        {
            live = Assert.Single(ProcessControl.Suspend(fixture.Name, fixture.Path).Processes);
            Assert.Equal(1, ProcessControl.Resume([live]).Affected);
            Assert.True(SpinWait.SpinUntil(() => !IsSuspended(probe), TimeSpan.FromSeconds(5)));
            Assert.Equal(ProcessControl.IdentityState.Running, ProcessControl.GetIdentityState(live));

            // The same PID with another creation time is a process that exited before the PID was reused.
            var exited = live with { CreationTimeFileTimeUtc = live.CreationTimeFileTimeUtc - 1 };
            Assert.Equal(ProcessControl.IdentityState.Gone, ProcessControl.GetIdentityState(exited));
            fixture.Repo.AddSuspendedProcess(
                fixture.Name, now.AddDays(-1), fixture.Path, [exited], null, SuspendSource.AutoRule);

            var result = AutoSuspendManager.SuspendTracked(
                fixture.Repo, fixture.Name, fixture.Path, now.AddMinutes(5), SuspendSource.Manual, now);

            Assert.Equal(1, result.Affected);
            Assert.Empty(result.AlreadySuspended);
            var state = fixture.Repo.GetSuspendedProcessState(fixture.Name)!;
            Assert.Equal(live, Assert.Single(state.ProcessIdentities));
            Assert.Equal(now, state.SuspendedUtc);
            Assert.Equal(now.AddMinutes(5), state.ResumeAtUtc);
            Assert.Equal(SuspendSource.Manual, state.Source);

            Assert.Equal(1, AutoSuspendManager.ResumeTracked(fixture.Repo, fixture.Name).Affected);
        }
        finally
        {
            StopProbe(probe);
            probe.Dispose();
        }

        Assert.True(SpinWait.SpinUntil(
            () => ProcessControl.GetIdentityState(live) == ProcessControl.IdentityState.Gone,
            TimeSpan.FromSeconds(5)));
    }

    [Theory]
    [InlineData(5, 30, 30)]
    [InlineData(30, 5, 30)]
    [InlineData(null, 5, null)]
    [InlineData(5, null, null)]
    public void LaterResumeTime_KeepsTheLongerHold(int? currentMinutes, int? requestedMinutes, int? expectedMinutes)
    {
        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        DateTime? At(int? minutes) => minutes is int value ? now.AddMinutes(value) : null;

        Assert.Equal(At(expectedMinutes), SuspendedProcessState.LaterResumeTime(At(currentMinutes), At(requestedMinutes)));
    }

    [Fact]
    public void SuspendTracked_LeavesAProcessThatIsAlreadySuspendedAlone()
    {
        using var fixture = new TrackedProbeFixture();
        using var probe = fixture.Start();
        IReadOnlyList<ProcessControl.ProcessIdentity> external = [];
        try
        {
            // Suspended without a usable record: by another tool, or by a record that was lost or unreadable.
            external = ProcessControl.Suspend(fixture.Name, fixture.Path).Processes;
            Assert.True(SpinWait.SpinUntil(() => IsSuspended(probe), TimeSpan.FromSeconds(5)));

            var result = AutoSuspendManager.SuspendTracked(fixture.Repo, fixture.Name, fixture.Path);

            Assert.Equal(0, result.Affected);
            Assert.Equal(probe.Id, Assert.Single(result.AlreadySuspended).ProcessId);
            Assert.Null(fixture.Repo.GetSuspendedProcessState(fixture.Name));

            Assert.Equal(1, ProcessControl.Resume(external).Affected);
            external = [];
            Assert.True(SpinWait.SpinUntil(() => !IsSuspended(probe), TimeSpan.FromSeconds(5)));
        }
        finally
        {
            if (external.Count > 0)
                ProcessControl.Resume(external);
            StopProbe(probe);
        }
    }

    [Fact]
    public void Suspend_NeverSuspendsTheExcludedCallingProcess()
    {
        using var fixture = new TrackedProbeFixture();
        using var probe = fixture.Start();
        try
        {
            var result = ProcessControl.Suspend(fixture.Name, fixture.Path, null, excludedProcessId: probe.Id);

            Assert.Equal(0, result.Matched);
            Assert.Equal(0, result.Affected);
            Assert.False(IsSuspended(probe));
        }
        finally
        {
            StopProbe(probe);
        }
    }

    [Fact]
    public void GetIdentityState_TreatsAnExitedProcessAsGoneWhateverItsExitCode()
    {
        string root = Path.Combine(Path.GetTempPath(), $"dam_exit_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string shell = Path.Combine(root, $"dam-exit-{Guid.NewGuid():N}.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), shell);
        string name = Path.GetFileNameWithoutExtension(shell);
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = shell,
            Arguments = "/d /q",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        _ = process.StandardOutput.ReadToEndAsync();
        try
        {
            // The shell waits for input, so its identity is captured before it is told to exit.
            var identity = Assert.Single(ProcessControl.Suspend(name, shell).Processes);
            Assert.Equal(1, ProcessControl.Resume([identity]).Affected);
            process.StandardInput.WriteLine("exit 259");
            process.StandardInput.Flush();

            // 259 is STILL_ACTIVE, and this test's handle keeps the exited process object alive.
            Assert.True(process.WaitForExit(15000));
            Assert.Equal(259, process.ExitCode);
            Assert.Equal(ProcessControl.IdentityState.Gone, ProcessControl.GetIdentityState(identity));
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Theory]
    [InlineData(@"C:\Apps\chrome.exe", "chrome", true)]
    [InlineData(@"C:\Apps\CHROME.EXE", "chrome", true)]
    [InlineData(@"C:\Apps\screen.scr", "screen.scr", true)]
    [InlineData(@"C:\Apps\writer.exe.exe", "writer.exe", true)]
    [InlineData(@"C:\Apps\writer.exe", "writer.exe", false)]
    [InlineData(@"C:\Apps\notchrome.exe", "chrome", false)]
    [InlineData(@"C:\Apps\chrome.exe.bak", "chrome", false)]
    public void ImageNameMatches_RequiresTheRequestedImage(string path, string name, bool expected)
        => Assert.Equal(expected, ProcessControl.ImageNameMatches(path, name));

    [Fact]
    public void MergeSuspension_FoldsNewInstancesIntoALiveHoldAndStartsAfreshOtherwise()
    {
        var then = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);
        var now = then.AddHours(1);
        var held = new ProcessControl.ProcessIdentity(10, 100, @"C:\Apps\w.exe");
        var exited = new ProcessControl.ProcessIdentity(20, 200, @"C:\Apps\w.exe");
        var reused = new ProcessControl.ProcessIdentity(20, 900, @"C:\Apps\w.exe");
        var current = new SuspendedProcessState("w", then, @"C:\Apps\w.exe", [held, exited], then.AddMinutes(30), SuspendSource.AutoRule);

        var merged = AutoSuspendManager.MergeSuspension(current, [exited], [reused], false, "W", now, null, now.AddMinutes(5), SuspendSource.Manual)!;
        Assert.Equal(("w", then, SuspendSource.AutoRule), (merged.Name, merged.SuspendedUtc, merged.Source));
        Assert.Equal(now.AddMinutes(5), merged.ResumeAtUtc);
        Assert.Equal(new[] { held, reused }, merged.ProcessIdentities.OrderBy(identity => identity.ProcessId));

        // Only processes another tool suspended were found: the hold is neither extended nor changed beyond pruning.
        var untouched = AutoSuspendManager.MergeSuspension(current, [exited], [], false, "w", now, null, null, SuspendSource.Manual)!;
        Assert.Equal(then.AddMinutes(30), untouched.ResumeAtUtc);
        Assert.Equal(held, Assert.Single(untouched.ProcessIdentities));
        var extended = AutoSuspendManager.MergeSuspension(current, [exited], [], true, "w", now, null, null, SuspendSource.Manual)!;
        Assert.Null(extended.ResumeAtUtc);

        // Every recorded identity is gone, or unreadable (empty): the request's own terms apply.
        foreach (var stale in new[] { current, current with { ProcessIdentities = [] } })
        {
            var fresh = AutoSuspendManager.MergeSuspension(stale, [held, exited], [reused], false, "W", now, "path", null, SuspendSource.Manual)!;
            Assert.Equal(("w", now, "path", (DateTime?)null, SuspendSource.Manual), (fresh.Name, fresh.SuspendedUtc, fresh.ExecutablePath, fresh.ResumeAtUtc, fresh.Source));
            Assert.Equal(reused, Assert.Single(fresh.ProcessIdentities));
        }

        // Nothing new: a record whose processes all exited is deleted; an unreadable one is kept.
        Assert.Null(AutoSuspendManager.MergeSuspension(current, [held, exited], [], true, "w", now, null, null, SuspendSource.Manual));
        var unreadable = current with { ProcessIdentities = [] };
        Assert.Same(unreadable, AutoSuspendManager.MergeSuspension(unreadable, [], [], false, "w", now, null, null, SuspendSource.Manual));
        Assert.Null(AutoSuspendManager.MergeSuspension(null, [], [], false, "w", now, null, null, SuspendSource.Manual));
    }

    [Fact]
    public void Suspend_SkipsAHeldIdentityEvenWhileItIsRunning()
    {
        using var fixture = new TrackedProbeFixture();
        using var probe = fixture.Start();
        try
        {
            var identity = Assert.Single(ProcessControl.Suspend(fixture.Name, fixture.Path).Processes);
            Assert.Equal(1, ProcessControl.Resume([identity]).Affected);
            Assert.True(SpinWait.SpinUntil(() => !IsSuspended(probe), TimeSpan.FromSeconds(5)));

            var result = ProcessControl.Suspend(fixture.Name, fixture.Path, [identity]);

            Assert.Equal(0, result.Affected);
            Assert.Equal(identity, Assert.Single(result.AlreadySuspended));
            Assert.False(IsSuspended(probe));
        }
        finally
        {
            StopProbe(probe);
        }
    }

    [Fact]
    public async Task SuspendTracked_DoesNotSuspendWhileAnotherTrayHoldsTheRecordTransaction()
    {
        using var fixture = new TrackedProbeFixture();
        using var probe = fixture.Start();
        using var inside = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();

        // A tray in another Windows session shares the database but not this session's mutex.
        var otherSession = new Thread(() => new MonitorRepository(fixture.DatabasePath).UpdateSuspendedProcess(
            fixture.Name,
            current =>
            {
                inside.Set();
                release.Wait(TimeSpan.FromSeconds(20));
                return current;
            }));
        otherSession.Start();
        try
        {
            Assert.True(inside.Wait(TimeSpan.FromSeconds(10)));
            var suspend = Task.Run(() => AutoSuspendManager.SuspendTracked(fixture.Repo, fixture.Name, fixture.Path));

            await Task.Delay(750);
            Assert.False(suspend.IsCompleted);
            Assert.False(IsSuspended(probe));

            release.Set();
            var result = await suspend.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(1, result.Affected);
            Assert.Equal(1, AutoSuspendManager.ResumeTracked(fixture.Repo, fixture.Name).Affected);
        }
        finally
        {
            release.Set();
            otherSession.Join();
            StopProbe(probe);
        }
    }

    private static bool IsSuspended(Process process)
    {
        process.Refresh();
        var threads = process.Threads.Cast<ProcessThread>().ToList();
        return threads.Count > 0 && threads.All(thread =>
            thread.ThreadState == System.Diagnostics.ThreadState.Wait
            && thread.WaitReason == ThreadWaitReason.Suspended);
    }

    /// <summary>A uniquely named copy of ping.exe plus a private database for tracked suspend tests.</summary>
    private sealed class TrackedProbeFixture : IDisposable
    {
        private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"dam_tracked_{Guid.NewGuid():N}");
        private readonly string _database;

        public TrackedProbeFixture()
        {
            Directory.CreateDirectory(_root);
            Path = System.IO.Path.Combine(_root, $"dam-probe-{Guid.NewGuid():N}.exe");
            File.Copy(System.IO.Path.Combine(Environment.SystemDirectory, "ping.exe"), Path);
            Name = System.IO.Path.GetFileNameWithoutExtension(Path);
            _database = System.IO.Path.Combine(_root, "monitor.db");
            Repo = new MonitorRepository(_database);
            Repo.EnsureSchema();
        }

        public string Path { get; }
        public string Name { get; }
        public MonitorRepository Repo { get; }
        public string DatabasePath => _database;

        public Process Start()
        {
            var process = StartProbe(Path);
            try
            {
                Assert.True(SpinWait.SpinUntil(() => IsListed(process.Id), TimeSpan.FromSeconds(5)));
                return process;
            }
            catch
            {
                StopProbe(process);
                process.Dispose();
                throw;
            }
        }

        private bool IsListed(int processId)
        {
            var processes = Process.GetProcessesByName(Name);
            try
            {
                return processes.Any(process => process.Id == processId);
            }
            finally
            {
                foreach (var process in processes)
                    process.Dispose();
            }
        }

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(_root, recursive: true); } catch { }
        }
    }

    private static Process StartProbe(string path)
        => Process.Start(new ProcessStartInfo
        {
            FileName = path,
            Arguments = "127.0.0.1 -n 30",
            UseShellExecute = false,
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("Could not start process-control probe.");

    private static void StopProbe(Process process)
    {
        if (process.HasExited)
            return;
        process.Kill(entireProcessTree: true);
        process.WaitForExit(5000);
    }
}