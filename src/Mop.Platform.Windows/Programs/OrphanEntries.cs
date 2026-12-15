using System.Diagnostics;
using Microsoft.Win32;
using Mop.Core.Logging;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>
/// Kaldırılan programdan geriye kalan başlangıç kayıtları ve servisler. Sadece hedef dosyası artık
/// olmayan ve programın klasörünü gösteren kayıtlar aday olur; silmeden hemen önce bu yeniden doğrulanır.
/// </summary>
internal static class OrphanEntries
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

    private static readonly (string Tag, RegistryHive Hive, RegistryView View)[] RunLocations =
    [
        ("HKCU", RegistryHive.CurrentUser, RegistryView.Registry64),
        ("HKLM", RegistryHive.LocalMachine, RegistryView.Registry64),
        ("HKLM32", RegistryHive.LocalMachine, RegistryView.Registry32),
    ];

    public static IEnumerable<Leftover> Find(IReadOnlyList<string> appFolders)
    {
        if (appFolders.Count == 0)
            yield break;
        foreach (var (tag, hive, view) in RunLocations)
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var key = root.OpenSubKey(RunKey);
            foreach (var name in key?.GetValueNames() ?? [])
            {
                if (key!.GetValue(name) is string command && IsOrphan(command, appFolders))
                    yield return new Leftover($@"{tag}\{RunKey}", IsRegistry: false, RequiresAdmin: tag != "HKCU", LeftoverKind.Startup, name);
            }
        }

        using var services = Registry.LocalMachine.OpenSubKey(ServicesKey);
        foreach (var name in services?.GetSubKeyNames() ?? [])
        {
            using var service = services!.OpenSubKey(name);
            if (service?.GetValue("ImagePath") is string image && IsOrphan(image, appFolders))
                yield return new Leftover($@"HKLM\{ServicesKey}\{name}", IsRegistry: false, RequiresAdmin: true, LeftoverKind.Service, name);
        }
    }

    /// <summary>Komutun programı bu klasörlerden birinde ve artık yok.</summary>
    internal static bool IsOrphan(string command, IReadOnlyList<string> appFolders)
    {
        var (file, _) = UninstallCommand.Split(Environment.ExpandEnvironmentVariables(command));
        if (!Path.IsPathFullyQualified(file))
            return false;
        var full = Path.GetFullPath(file);
        if (full.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase))
            return false;
        return appFolders.Any(f => full.StartsWith(f.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) && !File.Exists(full);
    }

    /// <summary>Silmeden hemen önce yeniden doğrular: kayıt hâlâ yok olan bir dosyayı mı gösteriyor.</summary>
    public static bool Remove(Leftover leftover, IReadOnlyList<string> appFolders)
    {
        try
        {
            if (leftover.Kind == LeftoverKind.Startup)
            {
                var (_, hive, view) = RunLocations.Single(l => leftover.Path.StartsWith(l.Tag + "\\", StringComparison.Ordinal) && leftover.Path == $@"{l.Tag}\{RunKey}");
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var key = root.OpenSubKey(RunKey, writable: true);
                if (key?.GetValue(leftover.Name) is not string command || !IsOrphan(command, appFolders))
                    return false;
                key.DeleteValue(leftover.Name!, throwOnMissingValue: false);
                Log.Info($"Removed orphan startup entry '{leftover.Name}'.");
                return true;
            }
            if (leftover.Kind == LeftoverKind.Service)
            {
                using (var service = Registry.LocalMachine.OpenSubKey($@"{ServicesKey}\{leftover.Name}"))
                {
                    if (service?.GetValue("ImagePath") is not string image || !IsOrphan(image, appFolders))
                        return false;
                }
                using var sc = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), ["delete", leftover.Name!])
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                })!;
                sc.WaitForExit();
                Log.Info($"Removed orphan service '{leftover.Name}' (sc exit {sc.ExitCode}).");
                return sc.ExitCode == 0;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException or InvalidOperationException)
        {
            Log.Warn($"Orphan entry '{leftover.Name}' could not be removed: {ex.Message}");
        }
        return false;
    }
}
