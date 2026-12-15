using Mop.Core.Hardware;
using Mop.Platform.Windows.Hardware;
using Xunit;

namespace Mop.Tests.Hardware;

public sealed class DiskActivityTests
{
    [Fact]
    public void ComputeRates_calculates_per_second_read_and_write_and_sorts_by_total()
    {
        var prev = new[]
        {
            new ProcessIoSample(100, "chrome", 1000, 2000),
            new ProcessIoSample(200, "code", 5000, 1000),
            new ProcessIoSample(300, "idleapp", 4000, 4000),
            new ProcessIoSample(400, "reused-old", 100, 100),
        };
        var curr = new[]
        {
            new ProcessIoSample(100, "chrome", 3000, 6000),      // +2000R, +4000W -> 1000R/s, 2000W/s
            new ProcessIoSample(200, "code", 15000, 1000),       // +10000R, 0W -> 5000R/s
            new ProcessIoSample(300, "idleapp", 4000, 4000),     // 0 activity -> filtered
            new ProcessIoSample(400, "reused-new", 9000, 9000),  // name mismatch -> ignored
        };

        var rates = DiskActivityTracker.ComputeRates(prev, curr, elapsedSeconds: 2.0);

        Assert.Equal(2, rates.Count);
        Assert.Equal("code", rates[0].Name);
        Assert.Equal(5000, rates[0].ReadBytesPerSec);
        Assert.Equal(0, rates[0].WriteBytesPerSec);

        Assert.Equal("chrome", rates[1].Name);
        Assert.Equal(1000, rates[1].ReadBytesPerSec);
        Assert.Equal(2000, rates[1].WriteBytesPerSec);
    }

    [Fact]
    public void WindowsDiskActivityMonitor_captures_current_process()
    {
        var monitor = new WindowsDiskActivityMonitor();
        var samples = monitor.CaptureSnapshot();
        Assert.NotEmpty(samples);
        Assert.Contains(samples, s => s.Pid == Environment.ProcessId);
    }
}
