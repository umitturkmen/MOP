using Mop.Platform.Windows.Hardware;

namespace Mop.Tests;

public class HardwareTests
{
    [Fact]
    public async Task System_summary_is_read_without_admin()
    {
        var summary = await new WindowsHardwareInfo(elevation: null).GetSummaryAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(summary);
        Assert.False(string.IsNullOrWhiteSpace(summary.Cpu));
        Assert.True(summary.Threads >= summary.Cores && summary.Cores > 0);
        Assert.True(summary.RamBytes > 1L << 30);
        Assert.InRange(summary.FreeRamBytes, 1, summary.RamBytes);
        Assert.NotEmpty(summary.Gpus);
        Assert.NotEmpty(summary.Disks);
        Assert.All(summary.Disks, d => Assert.True(d.SizeBytes > 0));
    }
}
