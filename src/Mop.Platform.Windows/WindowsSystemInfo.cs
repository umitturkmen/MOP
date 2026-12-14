using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using Mop.Core.Abstractions;

namespace Mop.Platform.Windows;

public sealed class WindowsSystemInfo : ISystemInfo
{
    private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    public SystemSummary GetSummary()
    {
        using var key = Registry.LocalMachine.OpenSubKey(CurrentVersionKey);
        var productName = key?.GetValue("ProductName") as string ?? "Windows";
        var displayVersion = key?.GetValue("DisplayVersion") as string ?? key?.GetValue("ReleaseId") as string;
        var build = int.TryParse(key?.GetValue("CurrentBuild") as string, out var b) ? b : Environment.OSVersion.Version.Build;
        var ubr = key?.GetValue("UBR") is int u ? u : 0;

        var version = displayVersion is null ? $"Build {build}.{ubr}" : $"{displayVersion} (Build {build}.{ubr})";

        return new SystemSummary(
            FormatOsName(productName, build),
            version,
            RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
            Environment.MachineName,
            IsElevated());
    }

    /// <summary>
    /// Windows 11 kayıt defterinde hâlâ "Windows 10" diye görünür; build 22000 ve üstü Windows 11'dir.
    /// </summary>
    public static string FormatOsName(string productName, int build) =>
        build >= 22000 && productName.StartsWith("Windows 10", StringComparison.Ordinal)
            ? "Windows 11" + productName["Windows 10".Length..]
            : productName;

    public static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
