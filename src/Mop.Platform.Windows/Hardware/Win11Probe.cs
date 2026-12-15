using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Mop.Platform.Windows.Hardware;

/// <summary>Windows 11 kontrolleri için yönetici yetkisi istemeyen okumalar.</summary>
internal static partial class Win11Probe
{
    private const uint ProcessorFeatureSse42 = 38;
    private const int FirmwareTypeUefi = 2;

    public static bool Sse42() => IsProcessorFeaturePresent(ProcessorFeatureSse42) != 0;

    public static bool? Uefi() => GetFirmwareType(out var type) != 0 ? type == FirmwareTypeUefi : null;

    /// <summary>Güvenli Önyükleme durumu (Confirm-SecureBootUEFI yönetici ister, bu anahtar istemez).</summary>
    public static bool? SecureBoot() =>
        Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null) is int value
            ? value == 1
            : null;

    public static long? SystemDiskBytes()
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!).TotalSize;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>tpmtool çıktısından "TPM Version: 2.0"; TPM yoksa "0", okunamazsa null.</summary>
    public static async Task<string?> TpmVersionAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\tpmtool.exe"), "getdeviceinformation")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            })!;
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return ParseTpm(output);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    internal static string? ParseTpm(string output)
    {
        string? present = null, version = null;
        foreach (var line in output.Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0)
                continue;
            var key = line[..colon].Trim().TrimStart('-').Trim();
            var value = line[(colon + 1)..].Trim();
            if (key.Equals("TPM Present", StringComparison.OrdinalIgnoreCase))
                present = value;
            else if (key.Equals("TPM Version", StringComparison.OrdinalIgnoreCase))
                version = value;
        }
        if (present is not null && present.Equals("False", StringComparison.OrdinalIgnoreCase))
            return "0";
        return string.IsNullOrEmpty(version) ? null : version;
    }

    [LibraryImport("kernel32.dll")]
    private static partial int IsProcessorFeaturePresent(uint feature);

    [LibraryImport("kernel32.dll")]
    private static partial int GetFirmwareType(out int type);
}
