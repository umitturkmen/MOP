using Mop.Core.Abstractions;
using Mop.Platform.Windows;

namespace Mop.Tests;

public class WindowsTests
{
    [Theory]
    [InlineData("Windows 10 Pro", 26100, "Windows 11 Pro")]
    [InlineData("Windows 10 Home", 22000, "Windows 11 Home")]
    [InlineData("Windows 10 Pro", 19045, "Windows 10 Pro")]
    [InlineData("Windows 10 Enterprise LTSC 2021", 19044, "Windows 10 Enterprise LTSC 2021")]
    public void Windows_11_is_detected_from_the_build(string productName, int build, string expected) =>
        Assert.Equal(expected, WindowsSystemInfo.FormatOsName(productName, build));

    [Fact]
    public void Summary_is_read_from_this_machine()
    {
        var summary = new WindowsSystemInfo().GetSummary();
        Assert.StartsWith("Windows", summary.OsName);
        Assert.Contains("Build", summary.OsVersion);
        Assert.False(string.IsNullOrWhiteSpace(summary.MachineName));
    }

    [Fact]
    public void Unknown_elevated_command_is_rejected() =>
        Assert.Equal(ElevatedCommand.UnknownCommand, ElevatedHost.Run(["no-such-command"]));
}
