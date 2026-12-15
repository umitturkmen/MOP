using System.IO.Compression;
using Mop.Core.Diagnostics;
using Mop.Core.Hardware;
using Xunit;

namespace Mop.Tests.Diagnostics;

public sealed class SupportBundleTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mop-support-tests-" + Guid.NewGuid().ToString("N")[..8]);

    public SupportBundleTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Create_packs_logs_settings_and_report_with_redacted_user_paths()
    {
        var logDir = Path.Combine(_root, "logs");
        Directory.CreateDirectory(logDir);
        File.WriteAllText(Path.Combine(logDir, "mop-20261215.log"), @"2026-12-15 [INFO] Cleaned C:\Users\Alice\AppData\Local\Temp");
        File.WriteAllText(Path.Combine(logDir, "ignore.bin"), "binary");

        var settingsFile = Path.Combine(_root, "settings.json");
        File.WriteAllText(settingsFile, """{"Language":"tr","Exclusions":["C:\\Users\\Alice\\Work"]}""");

        var summary = new HardwareSummary(
            Cpu: "AMD Ryzen 7 7800X3D",
            Cores: 8,
            Threads: 16,
            MaxClockMhz: 5000,
            RamBytes: 32L * 1024 * 1024 * 1024,
            FreeRamBytes: 16L * 1024 * 1024 * 1024,
            Board: "ASUSTeK B650",
            Bios: "2413",
            BootTime: null,
            Gpus: [new("RTX 4070", "560.94")],
            Disks: [new("Samsung 990 Pro", "SSD", "NVMe", 1000L * 1024 * 1024 * 1024, "Healthy")],
            Batteries: []);

        var report = SupportBundle.FormatSystemReport(summary, "0.5.0", "Windows 11");

        using var ms = new MemoryStream();
        var result = SupportBundle.Create(ms, logDir, settingsFile, report, "0.5.0", userProfile: @"C:\Users\Alice");

        Assert.Equal(1, result.LogFileCount);
        Assert.True(result.HasSettings);
        Assert.True(result.HasSystemReport);

        ms.Position = 0;
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Contains(zip.Entries, e => e.FullName == "system-report.txt");
        Assert.Contains(zip.Entries, e => e.FullName == "settings.json");
        Assert.Contains(zip.Entries, e => e.FullName == "logs/mop-20261215.log");
        Assert.DoesNotContain(zip.Entries, e => e.FullName.Contains("ignore.bin"));

        using var settingsReader = new StreamReader(zip.GetEntry("settings.json")!.Open());
        var settingsContent = settingsReader.ReadToEnd();
        Assert.DoesNotContain("Alice", settingsContent);
        Assert.Contains("%USERPROFILE%", settingsContent);

        using var logReader = new StreamReader(zip.GetEntry("logs/mop-20261215.log")!.Open());
        var logContent = logReader.ReadToEnd();
        Assert.DoesNotContain("Alice", logContent);
        Assert.Contains("%USERPROFILE%", logContent);

        using var reportReader = new StreamReader(zip.GetEntry("system-report.txt")!.Open());
        var reportContent = reportReader.ReadToEnd();
        Assert.Contains("MOP v0.5.0", reportContent);
        Assert.Contains("AMD Ryzen 7 7800X3D", reportContent);
        Assert.Contains("Samsung 990 Pro", reportContent);
    }

    [Fact]
    public void Create_works_when_logs_and_settings_are_missing()
    {
        using var ms = new MemoryStream();
        var result = SupportBundle.Create(
            ms,
            logDir: Path.Combine(_root, "nonexistent-logs"),
            settingsFile: Path.Combine(_root, "nonexistent-settings.json"),
            systemReport: null,
            appVersion: "0.5.0");

        Assert.Equal(0, result.LogFileCount);
        Assert.False(result.HasSettings);
        Assert.True(result.HasSystemReport);

        ms.Position = 0;
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Single(zip.Entries);
        Assert.Equal("system-report.txt", zip.Entries[0].FullName);
    }
}
