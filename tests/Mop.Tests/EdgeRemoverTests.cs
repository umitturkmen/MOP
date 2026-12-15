using Mop.Platform.Windows.Programs;

namespace Mop.Tests;

public sealed class EdgeRemoverTests
{
    private const string X86 = @"C:\Program Files (x86)";

    [Theory]
    [InlineData("\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\159.0.4402.55\\Installer\\setup.exe\" --uninstall --msedge --system-level",
        @"C:\Program Files (x86)\Microsoft\Edge\Application\159.0.4402.55\Installer\setup.exe")]
    [InlineData(@"C:\Program Files (x86)\Microsoft\Edge\Application\1.0\Installer\setup.exe --uninstall",
        @"C:\Program Files (x86)\Microsoft\Edge\Application\1.0\Installer\setup.exe")]
    [InlineData("\"C:\\Temp\\setup.exe\" --uninstall", null)]
    [InlineData("\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\..\\..\\..\\evil\\Installer\\setup.exe\"", null)]
    [InlineData("\"C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\1.0\\Installer\\other.exe\"", null)]
    public void OnlyTheEdgeInstallerIsAccepted(string command, string? expected) =>
        Assert.Equal(expected, EdgeRemover.ParseSetupPath(command, X86));

    [Fact]
    public void InstalledEdgeIsFound() =>
        Assert.Equal(File.Exists(EdgeRemover.FindSetup() ?? ""), EdgeRemover.IsInstalled());
}
