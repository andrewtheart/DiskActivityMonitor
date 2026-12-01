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

        pump.Start();

        Assert.True(pump.Join(Wait));
        Assert.Same(error, pump.Failure);
    }

    [Fact]
    public void LoopThatReturnsOnItsOwn_IsAFailure()
    {
        var pump = new EventPump(() => { }, "test-pump");

        pump.Start();

        Assert.True(pump.Join(Wait));
        Assert.IsType<InvalidOperationException>(pump.Failure);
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
}
