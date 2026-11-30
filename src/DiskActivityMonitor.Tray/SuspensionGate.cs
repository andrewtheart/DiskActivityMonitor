namespace DiskActivityMonitor.Tray;

/// <summary>
/// Serializes suspend and resume bookkeeping across the tray, the short-lived process Windows
/// starts to service a notification click, and their threads. Each operation reads the
/// suspended-process record, acts on the processes and rewrites the record; two of them
/// interleaving could suspend a process twice or drop identities that are still suspended.
/// </summary>
internal static class SuspensionGate
{
    internal const string MutexName = @"Local\DiskActivityMonitor.ProcessSuspension";

    // Holders only enumerate processes and run short SQLite statements (busy timeout 5 s).
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Waits for the gate and returns the handle that releases it. Re-entrant on the same thread,
    /// and an owner that exited without releasing it does not block later callers.
    /// </summary>
    public static IDisposable Enter()
    {
        var mutex = new Mutex(initiallyOwned: false, MutexName);
        bool acquired;
        try
        {
            acquired = mutex.WaitOne(WaitLimit);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }
        catch
        {
            mutex.Dispose();
            throw;
        }

        if (!acquired)
        {
            mutex.Dispose();
            throw new TimeoutException("Timed out waiting for another suspend or resume to finish.");
        }

        return new Release(mutex);
    }

    private sealed class Release(Mutex mutex) : IDisposable
    {
        private Mutex? _mutex = mutex;

        public void Dispose()
        {
            var owned = Interlocked.Exchange(ref _mutex, null);
            if (owned is null)
                return;
            try
            {
                owned.ReleaseMutex();
            }
            finally
            {
                owned.Dispose();
            }
        }
    }
}
