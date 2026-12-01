using DiskActivityMonitor.Core.Collection;
using DiskActivityMonitor.Service;

namespace DiskActivityMonitor.Tests;

public sealed class EventPumpTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public void LoopThatThrows_IsAFailure()
    {
        // Issue #11: the ETW pump swallowed every exception, so a dead session looked idle.
        var error = new IOException("session lost");
        var pump = new EventPump(() => throw error, "test-pump");
        DateTime before = DateTime.UtcNow;

        pump.Start();

        Assert.True(pump.Join(Wait));
        Assert.Same(error, pump.Failure!.Error);
        Assert.InRange(pump.Failure.StoppedUtc, before, DateTime.UtcNow);
    }

    [Fact]
    public void LoopThatReturnsOnItsOwn_IsAFailure()
    {
        var pump = new EventPump(() => { }, "test-pump");

        pump.Start();

        Assert.True(pump.Join(Wait));
        Assert.IsType<InvalidOperationException>(pump.Failure!.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoopEndingAfterRequestStop_IsNotAFailure(bool throws)
    {
        using var release = new ManualResetEventSlim();
        var pump = new EventPump(() =>
        {
            release.Wait(Wait);
            if (throws) throw new ObjectDisposedException("session");
        }, "test-pump");
        pump.Start();
        Assert.Null(pump.Failure);

        pump.RequestStop();
        release.Set();

        Assert.True(pump.Join(Wait));
        Assert.Null(pump.Failure);
    }

    // The ETW reader itself must surface its pump's failure through IProcessIoReader.Failure, whose
    // default is null: these go through the interface, without starting a kernel session.

    [Fact]
    public void EtwReader_SessionLoopThatThrows_ReportsAFailure()
    {
        var error = new IOException("session lost");
        using var stopCalled = new ManualResetEventSlim();
        IProcessIoReader reader = new EtwProcessIoReader(() => throw error, stopCalled.Set);
        try
        {
            Assert.True(SpinWait.SpinUntil(() => reader.Failure is not null, Wait));
            Assert.Same(error, reader.Failure!.Error);
        }
        finally
        {
            reader.Dispose();
        }
        Assert.True(stopCalled.IsSet);
    }

    [Fact]
    public void EtwReader_SessionLoopThatReturns_ReportsAFailure()
    {
        IProcessIoReader reader = new EtwProcessIoReader(() => { }, () => { });
        try
        {
            Assert.True(SpinWait.SpinUntil(() => reader.Failure is not null, Wait));
            Assert.IsType<InvalidOperationException>(reader.Failure!.Error);
        }
        finally
        {
            reader.Dispose();
        }
    }

    [Fact]
    public void EtwReader_Dispose_EndsTheSessionWithoutReportingAFailure()
    {
        using var release = new ManualResetEventSlim();
        using var returned = new ManualResetEventSlim();
        IProcessIoReader reader = new EtwProcessIoReader(
            () =>
            {
                release.Wait(Wait);
                returned.Set();
            },
            // Stopping the session ends Process(); give the loop time to finish before Dispose goes on,
            // so a stop that was not marked as intended first would be reported.
            () =>
            {
                release.Set();
                returned.Wait(Wait);
                Thread.Sleep(200);
            });
        Assert.Null(reader.Failure);

        reader.Dispose();

        Assert.True(returned.IsSet);
        Assert.Null(reader.Failure);
    }
}
