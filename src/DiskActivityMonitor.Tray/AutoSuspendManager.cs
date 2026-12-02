using DiskActivityMonitor.Core;
using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Core.Configuration;
using DiskActivityMonitor.Core.Data;
using DiskActivityMonitor.Core.Models;

namespace DiskActivityMonitor.Tray;

/// <summary>What happened (or needs to happen) for one auto-suspend rule during evaluation.</summary>
internal enum SuspendOutcome { ConfirmNeeded, AutoSuspended, AutoSuspendFailed, NotRecorded }

/// <summary>A single auto-suspend decision produced by <see cref="AutoSuspendManager.Evaluate"/>.</summary>
internal sealed record SuspendEvent(
    AutoSuspendRule Rule,
    long WrittenBytes,
    SuspendOutcome Outcome,
    ProcessControl.Result Result,
    SuspensionNotRecordedException? NotRecorded = null);

/// <summary>A suspension whose interval elapsed and which the app therefore resumed.</summary>
internal sealed record ExpiredSuspension(string ProcessName, SuspendSource Source, ProcessControl.Result Result);

/// <summary>
/// A suspend request suspended processes but its record could not be written, so the app could
/// never list or resume them. The app resumed them again where it could. <see cref="StillSuspended"/>
/// lists any it could not, and <see cref="Recorded"/> says whether a second write saved those to
/// the record, where the usual resume and automatic expiry can reach them.
/// </summary>
internal sealed class SuspensionNotRecordedException : Exception
{
    public SuspensionNotRecordedException(
        string processName,
        IReadOnlyList<ProcessControl.ProcessIdentity> suspended,
        ProcessControl.Result undo,
        bool recorded,
        Exception error)
        : base(Describe(processName, undo.Unresolved, recorded, error), error)
    {
        ProcessName = processName;
        Suspended = suspended;
        Undo = undo;
        Recorded = recorded;
    }

    public string ProcessName { get; }

    /// <summary>The processes the failed request suspended.</summary>
    public IReadOnlyList<ProcessControl.ProcessIdentity> Suspended { get; }

    /// <summary>The attempt to resume <see cref="Suspended"/> again.</summary>
    public ProcessControl.Result Undo { get; }

    /// <summary>Processes the request suspended that could not be resumed again.</summary>
    public IReadOnlyList<ProcessControl.ProcessIdentity> StillSuspended => Undo.Unresolved;

    /// <summary>True when <see cref="StillSuspended"/> was saved to the suspension record.</summary>
    public bool Recorded { get; }

    private static string Describe(
        string processName,
        IReadOnlyList<ProcessControl.ProcessIdentity> stillSuspended,
        bool recorded,
        Exception error)
    {
        if (stillSuspended.Count == 0)
            return $"Could not record the suspension of '{processName}', so it was resumed again: {error.Message}";
        string pids = string.Join(", ", stillSuspended.Select(identity => identity.ProcessId));
        return recorded
            ? $"Could not record the suspension of '{processName}' or resume it again; PID {pids} was recorded on a second attempt: {error.Message}"
            : $"Could not record the suspension of '{processName}' or resume it again; PID {pids} stays suspended without a record: {error.Message}";
    }
}

/// <summary>
/// Evaluates the configured auto-suspend rules against recent per-process write volume and
/// carries out (or requests confirmation for) suspensions. Suspended processes are tracked in
/// the database so they can be listed and resumed, and so a rule does not re-fire while its
/// target is already suspended. Confirm-mode rules are rate-limited so the user is not prompted
/// on every evaluation tick.
/// </summary>
internal sealed class AutoSuspendManager
{
    private readonly MonitorRepository _repo;
    private readonly UserSettingsStore _userSettings;
    private readonly Func<IReadOnlyCollection<ProcessControl.ProcessIdentity>, ProcessControl.Result> _resume;
    private readonly Dictionary<string, DateTime> _lastPrompt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _autoSuspendRetryAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failedResumes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan PromptCooldown = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResumeRetryInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan AutoSuspendRetryInterval = TimeSpan.FromMinutes(5);

    public AutoSuspendManager(
        MonitorRepository repo,
        UserSettingsStore userSettings,
        Func<IReadOnlyCollection<ProcessControl.ProcessIdentity>, ProcessControl.Result>? resume = null)
    {
        _repo = repo;
        _userSettings = userSettings;
        _resume = resume ?? ProcessControl.Resume;
        AutoSuspendAction = (name, executablePath, nowUtc) => Suspend(name, executablePath, SuspendSource.AutoRule, nowUtc);
    }

    /// <summary>How an auto-mode rule suspends its target; tests substitute outcomes no real process can give safely.</summary>
    internal Func<string, string?, DateTime, ProcessControl.Result> AutoSuspendAction { get; set; }

    /// <summary>
    /// Checks every enabled rule at <paramref name="nowUtc"/>. Auto-mode rules whose target is
    /// over its limit are suspended immediately; confirm-mode rules return a <see cref="SuspendEvent"/>
    /// asking the caller to prompt the user. Already-suspended or not-running targets are skipped.
    /// </summary>
    public List<SuspendEvent> Evaluate(DateTime nowUtc)
    {
        var events = new List<SuspendEvent>();
        var rules = _userSettings.Current.AutoSuspendRules;
        if (rules.Count == 0) return events;

        // Per-process data is bucketed per minute, so align the window to the last completed minute.
        var end = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, nowUtc.Minute, 0, DateTimeKind.Utc);
        var from = end.AddHours(-1);
        var suspended = _repo.GetSuspendedProcessNames();

        try
        {
            foreach (var rule in rules)
            {
                if (!rule.Enabled || string.IsNullOrWhiteSpace(rule.ProcessName)) continue;
                if (suspended.Contains(rule.ProcessName)) continue;       // already suspended by us
                if (!ProcessControl.IsRunning(rule.ProcessName, rule.ExecutablePath)) continue; // nothing to act on

                long written = _repo.GetProcessWrite(rule.ProcessName, from, end);
                double thresholdBytes = rule.ThresholdGbPerHour * ByteFormat.GB;
                if (thresholdBytes <= 0 || written < thresholdBytes) continue;

                if (CanAutoSuspend(rule))
                {
                    // An attempt that failed - access denied, or a suspension that could not be recorded and
                    // was undone - is not repeated, and re-notified, on every tick while the cause persists.
                    if (_autoSuspendRetryAt.TryGetValue(rule.ProcessName, out var retryAt) && nowUtc < retryAt)
                        continue;

                    ProcessControl.Result result;
                    try
                    {
                        using (SuspensionGate.Enter())
                        {
                            // A notification may have suspended it since the snapshot above. A rule must not
                            // extend or otherwise change a hold the user chose, so it only acts on untracked names.
                            if (_repo.GetSuspendedProcessState(rule.ProcessName) is not null)
                                continue;
                            result = AutoSuspendAction(rule.ProcessName, rule.ExecutablePath, nowUtc);
                        }
                    }
                    catch (SuspensionNotRecordedException notRecorded)
                    {
                        _autoSuspendRetryAt[rule.ProcessName] = nowUtc + AutoSuspendRetryInterval;
                        events.Add(new SuspendEvent(rule, written, SuspendOutcome.NotRecorded, notRecorded.Undo, notRecorded));
                        continue;
                    }
                    _autoSuspendRetryAt.Remove(rule.ProcessName);
                    if (result.Affected == 0 && result.AlreadySuspended.Count > 0 && !result.AccessDenied)
                        continue; // already suspended outside the app and nothing failed; nothing was done
                    if (result.Affected == 0)
                        _autoSuspendRetryAt[rule.ProcessName] = nowUtc + AutoSuspendRetryInterval;
                    events.Add(new SuspendEvent(rule, written,
                        result.Affected > 0 ? SuspendOutcome.AutoSuspended : SuspendOutcome.AutoSuspendFailed, result));
                }
                else
                {
                    // Don't re-prompt for the same process within the cooldown.
                    if (_lastPrompt.TryGetValue(rule.ProcessName, out var last) && nowUtc - last < PromptCooldown)
                        continue;
                    _lastPrompt[rule.ProcessName] = nowUtc;
                    events.Add(new SuspendEvent(rule, written, SuspendOutcome.ConfirmNeeded, default));
                }
            }
        }
        catch when (events.Count > 0)
        {
            // A later rule failed (typically the database). Hand back what already happened - a suspension,
            // or one that could not be recorded - instead of losing it with the exception; the next tick
            // evaluates the remaining rules again.
        }

        return events;
    }

    /// <summary>Suspends matching processes and records their exact identities.</summary>
    /// <exception cref="SuspensionNotRecordedException">Processes were suspended but could not be recorded.</exception>
    public ProcessControl.Result Suspend(
        string name,
        string? executablePath = null,
        SuspendSource source = SuspendSource.Manual,
        DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        return SuspendTracked(
            _repo,
            name,
            executablePath,
            SuspendDurationOptions.ResumeAt(now, _userSettings.Current.DefaultSuspendMinutes),
            source,
            now,
            _resume);
    }

    /// <summary>Resumes only the identities previously suspended by this app.</summary>
    public ProcessControl.Result Resume(string name)
    {
        var result = ResumeTracked(_repo, name, _resume);
        _lastPrompt.Remove(name);
        return result;
    }

    /// <summary>
    /// Resumes every suspension whose chosen interval has elapsed. Suspensions recorded without a
    /// deadline ("until I resume it") are left alone.
    /// </summary>
    public List<ExpiredSuspension> ResumeExpired(DateTime nowUtc)
    {
        var resumed = new List<ExpiredSuspension>();
        foreach (var due in _repo.GetSuspendedProcessStates().Where(s => s.IsDue(nowUtc)))
        {
            using var gate = SuspensionGate.Enter();
            SuspendedProcessState? expired = null;
            ProcessControl.Result result = default;

            // Re-check, resume and rewrite inside one write transaction: a suspend may have extended
            // the deadline, or a resume cleared the record, since the list was read.
            _repo.UpdateSuspendedProcess(due.Name, current =>
            {
                if (current is null || !current.IsDue(nowUtc))
                    return current;
                expired = current;
                if (current.ProcessIdentities.Count == 0)
                {
                    result = new ProcessControl.Result(0, 0, false, IdentityUnavailable: true);
                    return null;
                }

                result = _resume(current.ProcessIdentities);
                // Identities that were resumed or whose process exited leave the record. Every other one
                // may still be suspended, whatever happened to the rest, so it stays recorded - backed
                // off rather than retried, and re-notified, on every tick.
                return result.Unresolved.Count == 0
                    ? null
                    : current with { ProcessIdentities = result.Unresolved, ResumeAtUtc = nowUtc + ResumeRetryInterval };
            });
            if (expired is null)
                continue;

            _lastPrompt.Remove(expired.Name);
            if (result.Unresolved.Count == 0)
            {
                _failedResumes.Remove(expired.Name);
                resumed.Add(new ExpiredSuspension(expired.Name, expired.Source, result));
            }
            else if (_failedResumes.Add(expired.Name))
            {
                resumed.Add(new ExpiredSuspension(expired.Name, expired.Source, result));
            }
        }
        return resumed;
    }

    /// <summary>
    /// Suspends matching processes and records their exact identities. A process this app already
    /// holds suspended is not suspended again: Windows nests suspensions, so a single resume would
    /// leave it frozen. Newly found instances join the existing record, which keeps the later of its
    /// current and the requested resume time. Once every recorded process has exited, the request
    /// starts a fresh record on its own terms.
    /// </summary>
    /// <exception cref="SuspensionNotRecordedException">
    /// Processes were suspended but the record could not be written. They were resumed again where
    /// possible; the exception says which were not, and whether a second write recorded those.
    /// </exception>
    internal static ProcessControl.Result SuspendTracked(
        MonitorRepository repo,
        string name,
        string? executablePath,
        DateTime? resumeAtUtc = null,
        SuspendSource source = SuspendSource.Manual,
        DateTime? nowUtc = null)
        => SuspendTracked(repo, name, executablePath, resumeAtUtc, source, nowUtc, ProcessControl.Resume);

    /// <summary>Test seam for <see cref="SuspendTracked(MonitorRepository, string, string?, DateTime?, SuspendSource, DateTime?)"/>.</summary>
    internal static ProcessControl.Result SuspendTracked(
        MonitorRepository repo,
        string name,
        string? executablePath,
        DateTime? resumeAtUtc,
        SuspendSource source,
        DateTime? nowUtc,
        Func<IReadOnlyCollection<ProcessControl.ProcessIdentity>, ProcessControl.Result> resume)
    {
        using var gate = SuspensionGate.Enter();
        var now = nowUtc ?? DateTime.UtcNow;
        var result = new ProcessControl.Result(0, 0, false);

        try
        {
            // The record read, the native suspension and the record write run inside one SQLite write
            // transaction. Every tray in every Windows session shares this database, so no other tray can
            // suspend the same processes between this one reading the record and writing it back.
            repo.UpdateSuspendedProcess(name, current =>
            {
                var gone = ExitedIdentities(current);
                var held = (current?.ProcessIdentities ?? []).Except(gone).ToList();

                result = ProcessControl.Suspend(name, executablePath, held);
                bool reachedHeld = result.AlreadySuspended.Any(found => held.Any(identity =>
                    identity.ProcessId == found.ProcessId && identity.CreationTimeFileTimeUtc == found.CreationTimeFileTimeUtc));
                return MergeSuspension(current, gone, result.Processes, reachedHeld, name, now, executablePath, resumeAtUtc, source);
            });
        }
        catch (Exception error) when (result.Processes.Count > 0)
        {
            // The write rolled back, so nothing records the processes just suspended and nothing would
            // ever resume them.
            throw UndoUnrecordedSuspension(repo, name, executablePath, resumeAtUtc, source, now, result.Processes, error, resume);
        }
        return result;
    }

    /// <summary>
    /// Resumes processes a request suspended but could not record. Any that stay suspended are
    /// written to the record in a fresh transaction, so the usual resume and expiry can still reach
    /// them; the returned exception reports the outcome either way.
    /// </summary>
    private static SuspensionNotRecordedException UndoUnrecordedSuspension(
        MonitorRepository repo,
        string name,
        string? executablePath,
        DateTime? resumeAtUtc,
        SuspendSource source,
        DateTime now,
        IReadOnlyList<ProcessControl.ProcessIdentity> suspended,
        Exception error,
        Func<IReadOnlyCollection<ProcessControl.ProcessIdentity>, ProcessControl.Result> resume)
    {
        ProcessControl.Result undo;
        try
        {
            undo = resume(suspended);
        }
        catch
        {
            undo = new ProcessControl.Result(suspended.Count, 0, false, UnresolvedProcesses: suspended, IdentityUnavailable: true);
        }

        bool recorded = false;
        if (undo.Unresolved.Count > 0)
        {
            try
            {
                // The rolled-back record is read afresh and pruned the same way, so a hold whose processes
                // all exited cannot pass its deadline on to the processes recorded here.
                repo.UpdateSuspendedProcess(name, current => MergeSuspension(
                    current, ExitedIdentities(current), undo.Unresolved, reachedHeld: false, name, now, executablePath, resumeAtUtc, source));
                recorded = true;
            }
            catch
            {
                // Reported through the exception: the caller tells the user which PIDs to recover by hand.
            }
        }
        return new SuspensionNotRecordedException(name, suspended, undo, recorded, error);
    }

    /// <summary>Recorded identities whose process verifiably exited, or whose PID was reused; they hold nothing.</summary>
    private static List<ProcessControl.ProcessIdentity> ExitedIdentities(SuspendedProcessState? current)
        => (current?.ProcessIdentities ?? [])
            .Where(identity => ProcessControl.GetIdentityState(identity) == ProcessControl.IdentityState.Gone)
            .ToList();

    /// <summary>
    /// Applies a suspend request to the record for <paramref name="name"/>. Recorded identities in
    /// <paramref name="gone"/> are dropped. If none remain, newly suspended identities start a fresh
    /// record on the request's terms, and a record whose identities all exited is deleted. Otherwise
    /// the record keeps its origin and suspension time, gains the new identities, and takes the later
    /// resume time - but only when the request reached a process the app holds
    /// (<paramref name="reachedHeld"/>) or suspended a new one.
    /// </summary>
    internal static SuspendedProcessState? MergeSuspension(
        SuspendedProcessState? current,
        IReadOnlyCollection<ProcessControl.ProcessIdentity> gone,
        IReadOnlyList<ProcessControl.ProcessIdentity> added,
        bool reachedHeld,
        string name,
        DateTime nowUtc,
        string? executablePath,
        DateTime? resumeAtUtc,
        SuspendSource source)
    {
        var kept = (current?.ProcessIdentities ?? []).Where(identity => !gone.Contains(identity)).ToList();
        if (current is null || kept.Count == 0)
        {
            if (added.Count > 0)
                return new SuspendedProcessState(current?.Name ?? name, nowUtc, executablePath, added, resumeAtUtc, source);
            // Every recorded process exited, so the record is stale; an unreadable (empty) one is left as is.
            return current is { ProcessIdentities.Count: > 0 } ? null : current;
        }

        if (added.Count == 0 && !reachedHeld)
            return current with { ProcessIdentities = kept };

        return current with
        {
            ProcessIdentities = SuspendedProcessState.OnePerProcessId(kept.Concat(added)),
            ResumeAtUtc = SuspendedProcessState.LaterResumeTime(current.ResumeAtUtc, resumeAtUtc),
        };
    }

    internal static ProcessControl.Result ResumeTracked(MonitorRepository repo, string name)
        => ResumeTracked(repo, name, ProcessControl.Resume);

    /// <summary>Test seam for <see cref="ResumeTracked(MonitorRepository, string)"/>.</summary>
    internal static ProcessControl.Result ResumeTracked(
        MonitorRepository repo,
        string name,
        Func<IReadOnlyCollection<ProcessControl.ProcessIdentity>, ProcessControl.Result> resume)
    {
        using var gate = SuspensionGate.Enter();
        var result = new ProcessControl.Result(0, 0, false, IdentityUnavailable: true);

        // Resume and rewrite inside one write transaction, like SuspendTracked, so no tray can change
        // the record between the resume and the write. Identities that were neither resumed nor
        // verifiably exited stay recorded.
        repo.UpdateSuspendedProcess(name, current =>
        {
            if (current is not { ProcessIdentities.Count: > 0 })
                return current;
            result = resume(current.ProcessIdentities);
            return result.Unresolved.Count > 0 ? current with { ProcessIdentities = result.Unresolved } : null;
        });
        return result;
    }

    internal static bool CanAutoSuspend(AutoSuspendRule rule)
        => rule.Mode == SuspendMode.Auto && !string.IsNullOrWhiteSpace(rule.ExecutablePath);
}
