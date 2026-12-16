using Mop.Core.Hardware;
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

public sealed class Win11CompatibilityTests
{
    [Theory]
    [InlineData("Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz", CheckResult.Pass)]
    [InlineData("Intel(R) Core(TM) i5-7600K CPU @ 3.80GHz", CheckResult.Fail)]
    [InlineData("Intel(R) Core(TM) i7-1165G7 @ 2.80GHz", CheckResult.Pass)]
    [InlineData("Intel(R) Core(TM) i5-1035G1 CPU @ 1.00GHz", CheckResult.Pass)]
    [InlineData("13th Gen Intel(R) Core(TM) i9-13900K", CheckResult.Pass)]
    [InlineData("Intel(R) Core(TM) Ultra 7 155H", CheckResult.Pass)]
    [InlineData("AMD Ryzen 5 7500F 6-Core Processor", CheckResult.Pass)]
    [InlineData("AMD Ryzen 7 2700X Eight-Core Processor", CheckResult.Pass)]
    [InlineData("AMD Ryzen 5 2400G with Radeon Vega Graphics", CheckResult.Fail)]
    [InlineData("AMD Ryzen 7 1700 Eight-Core Processor", CheckResult.Fail)]
    [InlineData("AMD Ryzen Threadripper 3970X 32-Core Processor", CheckResult.Pass)]
    [InlineData("AMD Ryzen AI 9 HX 370", CheckResult.Pass)]
    [InlineData("Intel(R) Pentium(R) CPU G4560", CheckResult.Unknown)]
    public void CpuGenerations(string cpu, CheckResult expected) => Assert.Equal(expected, Win11Compatibility.CpuGeneration(cpu));

    [Fact]
    public void MissingTpmFailsAndUnreadableIsUnknown()
    {
        var input = new CompatibilityInput("AMD Ryzen 5 7500F", 6, 3700, true, true, 16L << 30, 500L << 30, true, true, "2.0");
        Assert.All(Win11Compatibility.Evaluate(input), c => Assert.Equal(CheckResult.Pass, c.Result));
        Assert.Equal(CheckResult.Fail, Win11Compatibility.Evaluate(input with { TpmVersion = "0" }).Single(c => c.Id == "tpm").Result);
        Assert.Equal(CheckResult.Unknown, Win11Compatibility.Evaluate(input with { TpmVersion = null }).Single(c => c.Id == "tpm").Result);
        Assert.Equal(CheckResult.Unknown, Win11Compatibility.Evaluate(input with { SecureBoot = false }).Single(c => c.Id == "secure_boot").Result);
        Assert.Equal(CheckResult.Fail, Win11Compatibility.Evaluate(input with { RamBytes = 2L << 30 }).Single(c => c.Id == "ram").Result);
    }

    [Fact]
    public void TpmToolOutputIsParsed()
    {
        Assert.Equal("2.0", Mop.Platform.Windows.Hardware.Win11Probe.ParseTpm("-TPM Present: True\r\n-TPM Version: 2.0\r\n"));
        Assert.Equal("0", Mop.Platform.Windows.Hardware.Win11Probe.ParseTpm("-TPM Present: False\r\n"));
        Assert.Null(Mop.Platform.Windows.Hardware.Win11Probe.ParseTpm("garbage"));
    }

    [Fact]
    public async Task ThisMachineIsReadWithoutAdmin()
    {
        var hardware = new Mop.Platform.Windows.Hardware.WindowsHardwareInfo(elevation: null);
        var summary = await hardware.GetSummaryAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(summary);
        var input = await hardware.GetCompatibilityInputAsync(summary, TestContext.Current.CancellationToken);
        Assert.NotNull(input.Uefi);
        Assert.True(input.RamBytes > 0);
        Assert.NotEmpty(Win11Compatibility.Evaluate(input));
    }
}
