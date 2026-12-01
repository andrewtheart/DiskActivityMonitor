using DiskActivityMonitor.Core.Collection;

namespace DiskActivityMonitor.Service;

/// <summary>
/// Runs a blocking event-processing loop, such as <c>TraceEventSource.Process()</c>, on a background
/// thread, and records why and when it ended when nobody asked it to stop. The loop's owner can then
/// tell a session that died from one it shut down.
/// </summary>
internal sealed class EventPump
{
    private readonly Action _process;
    private readonly Thread _thread;
    private volatile bool _stopRequested;
    private volatile ProcessIoReaderFailure? _failure;

    public EventPump(Action process, string threadName)
    {
        _process = process;
        _thread = new Thread(Run) { IsBackground = true, Name = threadName };
    }

    /// <summary>
    /// Why the loop ended although <see cref="RequestStop"/> was not called (the exception it threw,
    /// or an <see cref="InvalidOperationException"/> when it returned normally), and when. Null while
    /// it runs.
    /// </summary>
    public ProcessIoReaderFailure? Failure => _failure;

    public void Start() => _thread.Start();

    /// <summary>Marks the coming end of the loop as intended. Call before stopping its event source.</summary>
    public void RequestStop() => _stopRequested = true;

    public bool Join(TimeSpan timeout) => _thread.Join(timeout);

    private void Run()
    {
        try
        {
            _process();
            if (!_stopRequested)
                _failure = new(new InvalidOperationException("Event processing returned although nothing asked it to stop."), DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            if (!_stopRequested)
                _failure = new(ex, DateTime.UtcNow);
        }
    }
}
