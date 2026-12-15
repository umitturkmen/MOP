using System.Diagnostics;
using Microsoft.Win32;
using Mop.Core.DiskAnalysis;
using Mop.Core.Logging;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>
/// Kaldırılan programdan geriye kalan başlangıç kayıtları, servisler, zamanlanmış görevler ve kırık kısayollar.
/// Sadece hedef dosyası artık olmayan ve programın klasörünü gösteren kayıtlar aday olur; silmeden hemen önce yeniden doğrulanır.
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

        // Kaldırılan programın klasörüne işaret eden kırık kısayollar (Masaüstü & Başlat Menüsü).
        foreach (var shortcut in FindBrokenShortcuts(appFolders))
            yield return shortcut;

        // Kaldırılan programın klasörüne işaret eden yetim zamanlanmış görevler.
        foreach (var task in FindOrphanTasks(appFolders))
            yield return task;
    }

    private static IEnumerable<Leftover> FindBrokenShortcuts(IReadOnlyList<string> appFolders)
    {
        var roots = new (Environment.SpecialFolder Folder, bool Admin)[]
        {
            (Environment.SpecialFolder.DesktopDirectory, false),
            (Environment.SpecialFolder.StartMenu, false),
            (Environment.SpecialFolder.CommonDesktopDirectory, true),
            (Environment.SpecialFolder.CommonStartMenu, true),
        };
        foreach (var (folder, admin) in roots)
        {
            var dir = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                continue;
            foreach (var lnk in BrokenShortcuts.ShortcutsIn(dir))
            {
                var target = TryReadShortcutTarget(lnk);
                if (string.IsNullOrWhiteSpace(target))
                    continue;
                if (IsOrphan(target, appFolders))
                    yield return new Leftover(lnk, IsRegistry: false, RequiresAdmin: admin, LeftoverKind.Shortcut, Path.GetFileName(lnk));
            }
        }
    }

    private static string? TryReadShortcutTarget(string lnkPath)
    {
        try
        {
            return ShellLink.ReadTarget(File.ReadAllBytes(lnkPath));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static IEnumerable<Leftover> FindOrphanTasks(IReadOnlyList<string> appFolders)
    {
        var tasksDir = Path.Combine(Environment.SystemDirectory, "Tasks");
        if (!Directory.Exists(tasksDir))
            yield break;
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(tasksDir, "*", SearchOption.AllDirectories);
        }
        catch (Exception)
        {
            yield break;
        }

        foreach (var file in files)
        {
            var rel = Path.GetRelativePath(tasksDir, file);
            if (rel.StartsWith("Microsoft\\", StringComparison.OrdinalIgnoreCase))
                continue;
            string xml;
            try
            {
                xml = File.ReadAllText(file);
            }
            catch (Exception)
            {
                continue;
            }
            var start = xml.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
            var end = start >= 0 ? xml.IndexOf("</Command>", start, StringComparison.OrdinalIgnoreCase) : -1;
            if (start < 0 || end < 0)
                continue;
            var cmd = xml[(start + 9)..end].Trim();
            if (IsOrphan(cmd, appFolders))
                yield return new Leftover($@"\{rel}", IsRegistry: false, RequiresAdmin: true, LeftoverKind.ScheduledTask, Path.GetFileName(rel));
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
            if (leftover.Kind == LeftoverKind.ScheduledTask)
            {
                using var sch = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), ["/Delete", "/TN", leftover.Path, "/F"])
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                })!;
                sch.WaitForExit();
                Log.Info($"Removed orphan scheduled task '{leftover.Path}' (exit {sch.ExitCode}).");
                return sch.ExitCode == 0;
            }
            if (leftover.Kind == LeftoverKind.Shortcut)
            {
                if (!File.Exists(leftover.Path) || !leftover.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    return false;
                var target = TryReadShortcutTarget(leftover.Path);
                if (string.IsNullOrWhiteSpace(target) || !IsOrphan(target, appFolders))
                    return false;
                File.Delete(leftover.Path);
                Log.Info($"Removed broken shortcut '{leftover.Path}'.");
                return true;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException or InvalidOperationException)
        {
            Log.Warn($"Orphan entry '{leftover.Name}' could not be removed: {ex.Message}");
        }
        return false;
    }
}
