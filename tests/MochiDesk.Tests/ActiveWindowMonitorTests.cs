using MochiDesk.App.Models;
using MochiDesk.App.Services;

namespace MochiDesk.Tests;

public class ActiveWindowMonitorTests
{
    [Fact]
    public void StartStopDispose_TransitionsStateCleanlyAndIsIdempotent()
    {
        var monitor = new ActiveWindowMonitor();

        Assert.False(monitor.IsRunning);

        monitor.Start();
        Assert.True(monitor.IsRunning);

        monitor.Stop();
        Assert.False(monitor.IsRunning);

        monitor.Dispose();
        monitor.Dispose();
        Assert.False(monitor.IsRunning);
    }

    [Fact]
    public void IsSameContext_DetectsDuplicatesAndTabTitleChanges()
    {
        var now = DateTimeOffset.UtcNow;
        var handle = new IntPtr(0x1234);
        var first = new WindowContext(handle, 1001, "msedge", "Quarterly Report - Edge", now);
        var duplicate = new WindowContext(handle, 1001, "MSEDGE", "Quarterly Report - Edge", now.AddSeconds(2));
        var tabChanged = new WindowContext(handle, 1001, "msedge", "YouTube - Edge", now.AddSeconds(5));

        Assert.False(ActiveWindowMonitor.IsSameContext(null, first));
        Assert.True(ActiveWindowMonitor.IsSameContext(first, duplicate));
        Assert.False(ActiveWindowMonitor.IsSameContext(first, tabChanged));
    }

    [Fact]
    public void TryGetWindowContext_ZeroHandle_ReturnsFalse()
    {
        bool result = NativeWindowInterop.TryGetWindowContext(IntPtr.Zero, Environment.ProcessId, out WindowContext? context);

        Assert.False(result);
        Assert.Null(context);
    }
}
