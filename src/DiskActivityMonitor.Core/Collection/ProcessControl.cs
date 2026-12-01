using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DiskActivityMonitor.Core.Collection;

/// <summary>
/// Suspends and resumes processes by image identity using the native NtSuspendProcess /
/// NtResumeProcess APIs. Suspending freezes every thread in the process, halting its I/O until
/// it is resumed. The caller must have sufficient rights over the target process (a same-user
/// process is fine; an elevated/other-user process requires the caller to be elevated).
/// </summary>
public static class ProcessControl
{
    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr processHandle);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr processHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(int access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    private const int PROCESS_SUSPEND_RESUME = 0x0800;
    private const int PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int SYNCHRONIZE = 0x00100000;
    private const int ERROR_ACCESS_DENIED = 5;
    private const int ERROR_INVALID_PARAMETER = 87;
    private const uint WAIT_OBJECT_0 = 0;
    private const uint WAIT_TIMEOUT = 0x102;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(
        IntPtr processHandle,
        int flags,
        StringBuilder executablePath,
        ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(
        IntPtr processHandle,
        out System.Runtime.InteropServices.ComTypes.FILETIME creationTime,
        out System.Runtime.InteropServices.ComTypes.FILETIME exitTime,
        out System.Runtime.InteropServices.ComTypes.FILETIME kernelTime,
        out System.Runtime.InteropServices.ComTypes.FILETIME userTime);

    /// <summary>Stable identity captured from the same handle used to suspend a process.</summary>
    public sealed record ProcessIdentity(int ProcessId, long CreationTimeFileTimeUtc, string ExecutablePath);

    /// <summary>Whether a recorded <see cref="ProcessIdentity"/> still names a running process.</summary>
    public enum IdentityState
    {
        /// <summary>The PID is running with the recorded creation time and executable path.</summary>
        Running,
        /// <summary>The process exited, or its PID now belongs to a different process.</summary>
        Gone,
        /// <summary>
        /// The process could not be inspected (typically access denied), or its PID and creation time
        /// match but its path does not; it may still be the recorded process.
        /// </summary>
        Unknown,
    }

    /// <summary>Outcome of a suspend/resume call across every instance of a process name.</summary>
    /// <param name="Matched">How many running processes carried the image name.</param>
    /// <param name="Affected">How many were successfully suspended/resumed.</param>
    /// <param name="AccessDenied">True when instances were found but none could be opened/changed.</param>
    /// <param name="UnresolvedProcesses">
    /// Recorded identities a resume did not release and that may still be suspended: access was
    /// denied, the identity could not be verified, or the native resume failed.
    /// </param>
    /// <param name="IdentityUnavailable">
    /// True when no exact identity was available, or a recorded one could not be verified.
    /// </param>
    /// <param name="AlreadySuspendedProcesses">
    /// Matching processes a suspend left alone because they are already suspended: the caller holds
    /// them, or every one of their threads is already suspended.
    /// </param>
    /// <param name="ExitedProcesses">
    /// Recorded identities a resume found had exited: the PID no longer exists, now belongs to a
    /// later process, or names a process object that has exited. Nothing is left to resume.
    /// </param>
    public readonly record struct Result(
        int Matched,
        int Affected,
        bool AccessDenied,
        IReadOnlyList<ProcessIdentity>? AffectedProcesses = null,
        IReadOnlyList<ProcessIdentity>? UnresolvedProcesses = null,
        bool IdentityUnavailable = false,
        IReadOnlyList<ProcessIdentity>? AlreadySuspendedProcesses = null,
        IReadOnlyList<ProcessIdentity>? ExitedProcesses = null)
    {
        public IReadOnlyList<ProcessIdentity> Processes => AffectedProcesses ?? [];
        public IReadOnlyList<ProcessIdentity> Unresolved => UnresolvedProcesses ?? [];
        public IReadOnlyList<ProcessIdentity> AlreadySuspended => AlreadySuspendedProcesses ?? [];
        public IReadOnlyList<ProcessIdentity> Exited => ExitedProcesses ?? [];
    }

    /// <summary>
    /// Suspends matching processes, optionally constrained to one executable path. Windows counts
    /// nested suspensions per thread, so a process is never suspended a second time: one whose exact
    /// identity is in <paramref name="alreadySuspended"/>, or whose threads are all suspended already,
    /// is reported in <see cref="Result.AlreadySuspended"/> instead. The calling process is never
    /// suspended.
    /// </summary>
    public static Result Suspend(
        string processName,
        string? executablePath = null,
        IReadOnlyCollection<ProcessIdentity>? alreadySuspended = null)
        => Suspend(processName, executablePath, alreadySuspended, Environment.ProcessId);

    /// <summary>Test seam for <see cref="Suspend(string, string?, IReadOnlyCollection{ProcessIdentity}?)"/> with another PID excluded.</summary>
    internal static Result Suspend(
        string processName,
        string? executablePath,
        IReadOnlyCollection<ProcessIdentity>? alreadySuspended,
        int excludedProcessId)
        => ForEach(processName, executablePath, suspend: true, alreadySuspended, excludedProcessId);

    /// <summary>Resumes matching processes, optionally constrained to one executable path.</summary>
    public static Result Resume(string processName, string? executablePath = null)
        => ForEach(processName, executablePath, suspend: false);

    /// <summary>
    /// Resumes only processes whose PID, creation time, and executable path still match. A recorded
    /// identity leaves <see cref="Result.Unresolved"/> only when it was resumed
    /// (<see cref="Result.Processes"/>) or its process is known to have exited
    /// (<see cref="Result.Exited"/>). Anything that cannot be verified - access denied, a failed
    /// identity query, a failed native resume - stays unresolved, since the process may still be
    /// suspended. Each identity is judged on its own.
    /// </summary>
    public static Result Resume(IReadOnlyCollection<ProcessIdentity> identities)
        => Resume(identities, Win32ResumeApi.Instance);

    /// <summary>Test seam for <see cref="Resume(IReadOnlyCollection{ProcessIdentity})"/> with substitute native calls.</summary>
    internal static Result Resume(IReadOnlyCollection<ProcessIdentity> identities, IResumeApi api)
    {
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(api);
        int matched = 0;
        int affected = 0;
        bool anyDenied = false;
        bool identityUnavailable = false;
        var affectedProcesses = new List<ProcessIdentity>();
        var unresolvedProcesses = new List<ProcessIdentity>();
        var exitedProcesses = new List<ProcessIdentity>();

        // An identity that was not resumed is dropped only when its process verifiably exited.
        void NotResumed(ProcessIdentity expected, bool denied)
        {
            if (api.GetIdentityState(expected) == IdentityState.Gone)
            {
                exitedProcesses.Add(expected);
                return;
            }
            unresolvedProcesses.Add(expected);
            if (denied)
                anyDenied = true;
            else
                identityUnavailable = true;
        }

        foreach (var expected in identities.DistinctBy(identity => identity.ProcessId))
        {
            IntPtr handle = api.Open(expected.ProcessId, out int openError);
            if (handle == IntPtr.Zero)
            {
                NotResumed(expected, denied: openError == ERROR_ACCESS_DENIED);
                continue;
            }

            try
            {
                if (!api.TryReadIdentity(handle, expected.ProcessId, out var current))
                {
                    NotResumed(expected, denied: false);
                    continue;
                }

                var state = CompareIdentity(current, expected);
                if (state == IdentityState.Gone)
                {
                    exitedProcesses.Add(expected);
                    continue;
                }
                if (state == IdentityState.Unknown)
                {
                    identityUnavailable = true;
                    unresolvedProcesses.Add(expected);
                    continue;
                }

                matched++;
                if (api.Resume(handle) == 0)
                {
                    affected++;
                    affectedProcesses.Add(current);
                }
                else
                {
                    NotResumed(expected, denied: true);
                }
            }
            finally
            {
                api.Close(handle);
            }
        }

        return new Result(
            matched,
            affected,
            anyDenied,
            affectedProcesses,
            unresolvedProcesses,
            identityUnavailable,
            ExitedProcesses: exitedProcesses);
    }

    /// <summary>The native calls <see cref="Resume(IReadOnlyCollection{ProcessIdentity})"/> makes.</summary>
    internal interface IResumeApi
    {
        /// <summary>Opens a PID for resume and identity queries; zero on failure, with the Win32 error.</summary>
        IntPtr Open(int processId, out int error);
        bool TryReadIdentity(IntPtr handle, int processId, out ProcessIdentity identity);
        /// <summary>NtResumeProcess; zero (STATUS_SUCCESS) when the process was resumed.</summary>
        int Resume(IntPtr handle);
        IdentityState GetIdentityState(ProcessIdentity identity);
        void Close(IntPtr handle);
    }

    internal sealed class Win32ResumeApi : IResumeApi
    {
        public static readonly Win32ResumeApi Instance = new();

        public IntPtr Open(int processId, out int error)
        {
            IntPtr handle = OpenProcess(PROCESS_SUSPEND_RESUME | PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            error = handle == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
            return handle;
        }

        public bool TryReadIdentity(IntPtr handle, int processId, out ProcessIdentity identity)
            => ProcessControl.TryReadIdentity(handle, processId, out identity);

        public int Resume(IntPtr handle) => NtResumeProcess(handle);

        public IdentityState GetIdentityState(ProcessIdentity identity) => ProcessControl.GetIdentityState(identity);

        public void Close(IntPtr handle) => CloseHandle(handle);
    }

    /// <summary>
    /// Checks whether <paramref name="identity"/> still names a running process, by reopening its
    /// PID and comparing the creation time and executable path read from that handle.
    /// </summary>
    public static IdentityState GetIdentityState(ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IntPtr handle = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, identity.ProcessId);
        if (handle == IntPtr.Zero)
        {
            // OpenProcess reports ERROR_INVALID_PARAMETER for a PID that does not exist.
            return Marshal.GetLastWin32Error() == ERROR_INVALID_PARAMETER
                ? IdentityState.Gone
                : IdentityState.Unknown;
        }

        try
        {
            // An exited process stays openable while any handle to it remains open, and its exit
            // code can be any value (even STILL_ACTIVE), so ask whether the process object is
            // signaled. A PID belongs to one process object at a time, so a signaled object means
            // no running process has this PID.
            switch (WaitForSingleObject(handle, 0))
            {
                case WAIT_OBJECT_0:
                    return IdentityState.Gone;
                case WAIT_TIMEOUT:
                    break;
                default:
                    return IdentityState.Unknown;
            }

            if (!TryReadIdentity(handle, identity.ProcessId, out var current))
                return IdentityState.Unknown;
            return CompareIdentity(current, identity);
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>
    /// Compares an identity read from a live handle with a recorded one. Another creation time means
    /// the recorded process exited and its PID now belongs to a later process. The same PID and
    /// creation time with another path cannot be told apart from the recorded process, so it is
    /// <see cref="IdentityState.Unknown"/>: neither acted on nor treated as exited.
    /// </summary>
    private static IdentityState CompareIdentity(ProcessIdentity current, ProcessIdentity expected)
    {
        if (current.ProcessId != expected.ProcessId
            || current.CreationTimeFileTimeUtc != expected.CreationTimeFileTimeUtc)
            return IdentityState.Gone;
        return PathsEqual(current.ExecutablePath, expected.ExecutablePath)
            ? IdentityState.Running
            : IdentityState.Unknown;
    }

    /// <summary>True when at least one matching process is currently running.</summary>
    public static bool IsRunning(string processName, string? executablePath = null)
    {
        var procs = Process.GetProcessesByName(processName);
        try
        {
            if (string.IsNullOrWhiteSpace(executablePath))
                return procs.Length > 0;

            string expectedPath = NormalizePath(executablePath);
            foreach (var process in procs)
            {
                IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, process.Id);
                if (handle == IntPtr.Zero)
                    continue;
                try
                {
                    if (TryReadIdentity(handle, process.Id, out var identity)
                        && PathsEqual(identity.ExecutablePath, expectedPath))
                        return true;
                }
                finally
                {
                    CloseHandle(handle);
                }
            }
            return false;
        }
        finally
        {
            foreach (var process in procs)
                process.Dispose();
        }
    }

    private static Result ForEach(
        string processName,
        string? executablePath,
        bool suspend,
        IReadOnlyCollection<ProcessIdentity>? alreadySuspended = null,
        int excludedProcessId = 0)
    {
        var procs = Process.GetProcessesByName(processName);
        int affected = 0;
        int matched = 0;
        bool anyDenied = false;
        var affectedProcesses = new List<ProcessIdentity>();
        var alreadySuspendedProcesses = new List<ProcessIdentity>();
        string? expectedPath = string.IsNullOrWhiteSpace(executablePath)
            ? null
            : NormalizePath(executablePath);
        foreach (var process in procs)
        {
            // Suspending the calling process would freeze the very thread that has to resume it.
            if (suspend && process.Id == excludedProcessId)
            {
                process.Dispose();
                continue;
            }

            IntPtr handle = OpenProcess(
                PROCESS_SUSPEND_RESUME | PROCESS_QUERY_LIMITED_INFORMATION,
                false,
                process.Id);
            if (handle == IntPtr.Zero)
            {
                anyDenied |= Marshal.GetLastWin32Error() == ERROR_ACCESS_DENIED;
                process.Dispose();
                continue;
            }
            try
            {
                if (!TryReadIdentity(handle, process.Id, out var identity))
                {
                    anyDenied = true;
                    continue;
                }
                // The PID can have been reused by another program since the process list was taken.
                if (!ImageNameMatches(identity.ExecutablePath, processName))
                    continue;
                if (expectedPath is not null && !PathsEqual(identity.ExecutablePath, expectedPath))
                    continue;

                matched++;
                if (suspend
                    && (alreadySuspended?.Any(held => SameIdentity(identity, held)) == true || IsFullySuspended(process)))
                {
                    alreadySuspendedProcesses.Add(identity);
                    continue;
                }

                int status = suspend ? NtSuspendProcess(handle) : NtResumeProcess(handle);
                if (status == 0)
                {
                    affected++;
                    affectedProcesses.Add(identity);
                }
                else
                {
                    anyDenied = true;
                }
            }
            finally
            {
                CloseHandle(handle);
                process.Dispose();
            }
        }
        return new Result(
            matched,
            affected,
            anyDenied && affected == 0,
            affectedProcesses,
            AlreadySuspendedProcesses: alreadySuspendedProcesses);
    }

    private static bool TryReadIdentity(IntPtr handle, int processId, out ProcessIdentity identity)
    {
        var path = new StringBuilder(32768);
        int size = path.Capacity;
        if (!QueryFullProcessImageName(handle, 0, path, ref size)
            || !GetProcessTimes(handle, out var creation, out _, out _, out _))
        {
            identity = null!;
            return false;
        }

        long creationTime = ((long)creation.dwHighDateTime << 32) | (uint)creation.dwLowDateTime;
        identity = new ProcessIdentity(processId, creationTime, NormalizePath(path.ToString()));
        return true;
    }

    private static bool SameIdentity(ProcessIdentity current, ProcessIdentity expected)
        => current.ProcessId == expected.ProcessId
            && current.CreationTimeFileTimeUtc == expected.CreationTimeFileTimeUtc
            && PathsEqual(current.ExecutablePath, expected.ExecutablePath);

    /// <summary>
    /// True when <paramref name="path"/> is an image that <see cref="Process.ProcessName"/> reports as
    /// <paramref name="processName"/>: .NET strips exactly one trailing ".exe" from the file name.
    /// </summary>
    internal static bool ImageNameMatches(string path, string processName)
    {
        string file = Path.GetFileName(path);
        if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            file = file[..^4];
        return string.Equals(file, processName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when every thread in the process-list snapshot is waiting because it is suspended.</summary>
    private static bool IsFullySuspended(Process process)
    {
        try
        {
            var threads = process.Threads;
            if (threads.Count == 0)
                return false;
            foreach (ProcessThread thread in threads)
            {
                if (thread.ThreadState != System.Diagnostics.ThreadState.Wait
                    || thread.WaitReason != ThreadWaitReason.Suspended)
                    return false;
            }
            return true;
        }
        catch
        {
            return false; // the snapshot cannot say, so fall back to the identity check alone
        }
    }

    private static bool PathsEqual(string left, string right)
        => string.Equals(NormalizePath(left), NormalizePath(right), StringComparison.OrdinalIgnoreCase);

    private static string NormalizePath(string path)
        => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
