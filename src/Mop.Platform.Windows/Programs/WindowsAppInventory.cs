using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>Yetkili sürece giden artık temizleme isteği; yetkili süreç her yolu yeniden doğrular.</summary>
public sealed class LeftoverRequest
{
    public List<string> Paths { get; set; } = [];

    /// <summary>Kaldırılan programın klasörleri; kayıtlar sadece buraları gösteriyorsa silinir.</summary>
    public List<string> AppFolders { get; set; } = [];

    public List<Leftover> Entries { get; set; } = [];
}

[JsonSerializable(typeof(LeftoverRequest))]
[JsonSerializable(typeof(Leftover))]
public sealed partial class ProgramsJsonContext : JsonSerializerContext;

public sealed class WindowsAppInventory(IElevation elevation, IFileActions files) : IAppInventory
{
    public const string LeftoversCommand = "leftovers";

    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public async Task<IReadOnlyList<InstalledApp>> ListAsync(CancellationToken cancellationToken = default)
    {
        var store = ListStoreAppsAsync(cancellationToken);
        var extra = ExtraPackageManagers.ListInstalledAsync(cancellationToken);
        var desktop = await Task.Run(ListDesktopApps, cancellationToken);
        var steam = await Task.Run(SteamLibrary.List, cancellationToken);
        return [.. desktop, .. steam, .. await store, .. await extra];
    }

    private static List<InstalledApp> ListDesktopApps()
    {
        var apps = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var (hive, view, admin) in new[]
                 {
                     (RegistryHive.LocalMachine, RegistryView.Registry64, true),
                     (RegistryHive.LocalMachine, RegistryView.Registry32, true),
                     (RegistryHive.CurrentUser, RegistryView.Registry64, false),
                 })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = root.OpenSubKey(UninstallKey);
            if (uninstall is null)
                continue;
            foreach (var name in uninstall.GetSubKeyNames())
            {
                // Steam oyunları kütüphane kaydından, gerçek boyutlarıyla listelenir.
                if (name.StartsWith("Steam App ", StringComparison.Ordinal))
                    continue;
                using var key = uninstall.OpenSubKey(name);
                if (key is null || Read(key) is not { } app)
                    continue;
                app = app with { Id = $"{hive}|{view}|{name}", RequiresAdmin = admin };
                apps.TryAdd($"{app.Name}|{app.Version}", app);
            }
        }
        return [.. apps.Values];
    }

    /// <summary>Gizli bileşenler, güncellemeler ve kaldırma komutu olmayanlar listelenmez (BCU gibi).</summary>
    private static InstalledApp? Read(RegistryKey key)
    {
        var name = (key.GetValue("DisplayName") as string)?.Trim();
        var uninstall = key.GetValue("UninstallString") as string;
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(uninstall))
            return null;
        if (key.GetValue("SystemComponent") is 1 || key.GetValue("ParentKeyName") is not null)
            return null;
        if ((key.GetValue("ReleaseType") as string) is "Update" or "Hotfix" or "Security Update")
            return null;

        DateOnly? installed = DateOnly.TryParseExact(key.GetValue("InstallDate") as string, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        long? size = key.GetValue("EstimatedSize") is int kb && kb > 0 ? kb * 1024L : null;
        var quiet = key.GetValue("QuietUninstallString") as string ?? UninstallCommand.Quiet(uninstall);

        return new InstalledApp(
            Id: "",
            Name: name,
            Source: AppSource.Desktop,
            Publisher: (key.GetValue("Publisher") as string)?.Trim(),
            Version: key.GetValue("DisplayVersion") as string,
            SizeBytes: size,
            InstallDate: installed,
            InstallLocation: (key.GetValue("InstallLocation") as string)?.Trim().Trim('"'),
            UninstallCommand: uninstall,
            QuietUninstallCommand: quiet);
    }

    private static async Task<IReadOnlyList<InstalledApp>> ListStoreAppsAsync(CancellationToken cancellationToken)
    {
        // Sistem paketleri ve kaldırılamayanlar zaten listelenmez.
        const string script =
            "ConvertTo-Json -Compress -InputObject @(Get-AppxPackage -PackageTypeFilter Main | " +
            "Where-Object { -not $_.IsFramework -and -not $_.NonRemovable -and $_.SignatureKind -ne 'System' } | " +
            "Select-Object Name,PackageFullName,@{n='Version';e={[string]$_.Version}},InstallLocation,Publisher)";
        var packages = await PowerShellJson.RunAsync(script, PowerShellJsonContext.Default.AppxPackageArray, cancellationToken) ?? [];
        return packages.Select(p =>
        {
            var bloat = BloatCatalog.Find(p.Name);
            return new InstalledApp(
                Id: p.PackageFullName,
                Name: bloat?.FriendlyName ?? ReadableName(p.Name),
                Source: AppSource.Store,
                Publisher: PublisherName(p.Publisher),
                Version: p.Version,
                InstallLocation: p.InstallLocation,
                Bloat: bloat?.Rating ?? BloatRating.None,
                BloatNote: bloat?.Description);
        }).ToList();
    }

    /// <summary>"CN=Spotify AB, O=..." → "Spotify AB"; Store'un GUID yayıncı kimlikleri gösterilmez.</summary>
    private static string? PublisherName(string? subject)
    {
        var name = subject?.Split(',').FirstOrDefault(p => p.TrimStart().StartsWith("CN=", StringComparison.OrdinalIgnoreCase))?.Trim()[3..];
        return name is null || Guid.TryParse(name, out _) ? null : name;
    }

    /// <summary>"5319275A.WhatsAppDesktop" → "WhatsAppDesktop"</summary>
    internal static string ReadableName(string packageName)
    {
        var dot = packageName.IndexOf('.');
        return dot > 0 && dot < packageName.Length - 1 ? packageName[(dot + 1)..] : packageName;
    }

    public async Task<bool> UninstallAsync(InstalledApp app, bool quiet, CancellationToken cancellationToken = default)
    {
        Log.Info($"Uninstalling '{app.Name}' ({app.Source}, quiet={quiet}).");
        if (app.Source == AppSource.Store)
        {
            var result = await PowerShellJson.RunAsync(
                $"$ErrorActionPreference='Stop'; Remove-AppxPackage -Package {PowerShellJson.Quote(app.Id)}; ConvertTo-Json @()",
                PowerShellJsonContext.Default.AppxPackageArray, cancellationToken);
            return result is not null;
        }

        if (app.Source == AppSource.Steam)
        {
            // Steam kendi onay penceresini açar; sonucu bilinemez, oyun listeden yenilemede düşer.
            if (app.UninstallCommand is not { } url || !SteamLibrary.UninstallUrl().IsMatch(url))
                return false;
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
            return true;
        }

        if (app.Source is AppSource.Scoop or AppSource.Chocolatey or AppSource.Pip or AppSource.Npm)
            return await ExtraPackageManagers.UninstallAsync(app, cancellationToken);

        var command = quiet && app.QuietUninstallCommand is { } q ? q : app.UninstallCommand!;
        var (file, arguments) = UninstallCommand.Split(command);
        try
        {
            // Kaldırıcılar gerekirse kendi UAC istemini açar; ShellExecute bunu sağlar.
            using var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true });
            if (process is null)
                return false;
            await JobObjectWaiter.WaitForProcessTreeAsync(process, cancellationToken);
            Log.Info($"Uninstaller for '{app.Name}' exited with {process.ExitCode}.");
            return process.ExitCode is 0 or 3010 or 1641; // 3010/1641: yeniden başlatma gerekli
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Warn($"Uninstaller for '{app.Name}' could not start: {ex.Message}");
            return false;
        }
    }

    public IReadOnlyList<Leftover> FindLeftovers(InstalledApp app)
    {
        if (app.Source != AppSource.Desktop)
            return [];
        var names = CandidateNames(app.Name).ToList();
        var publisher = app.Publisher is { Length: >= 3 } p && !GenericNames.Contains(p) ? p : null;

        var roots = new (string Path, bool Admin)[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), true),
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), true),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), true),
            (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), false),
            (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), false),
        };

        var found = new List<Leftover>();
        var appFolders = AppFolders(app).ToList();
        found.AddRange(OrphanEntries.Find(appFolders));
        if (app.InstallLocation is { Length: > 3 } location && Directory.Exists(location) && IsSafeFolder(location))
            found.Add(new Leftover(location, false, !location.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase)));

        foreach (var (root, admin) in roots)
        {
            foreach (var name in names)
            {
                foreach (var candidate in new[] { Path.Combine(root, name), publisher is null ? null : Path.Combine(root, publisher, name) })
                {
                    if (candidate is not null && Directory.Exists(candidate) && IsSafeFolder(candidate))
                        found.Add(new Leftover(candidate, false, admin));
                }
            }
        }

        foreach (var name in names)
        {
            foreach (var key in new[] { $@"Software\{name}", publisher is null ? null : $@"Software\{publisher}\{name}" })
            {
                if (key is null)
                    continue;
                using var opened = Registry.CurrentUser.OpenSubKey(key);
                if (opened is not null)
                    found.Add(new Leftover($@"HKCU\{key}", true, false));
            }
        }

        return found.DistinctBy(l => l.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>CleanMyMac "App Reset": programı silmeden yalnızca AppData altındaki ayar/önbellek klasörlerini Geri Dönüşüm Kutusu'na taşır.</summary>
    public int ResetAppData(InstalledApp app)
    {
        if (app.Source != AppSource.Desktop)
            return 0;
        var names = CandidateNames(app.Name).ToList();
        var publisher = app.Publisher is { Length: >= 3 } p && !GenericNames.Contains(p) ? p : null;
        var userRoots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };

        var folders = new List<string>();
        foreach (var root in userRoots)
        {
            foreach (var name in names)
            {
                foreach (var candidate in new[] { Path.Combine(root, name), publisher is null ? null : Path.Combine(root, publisher, name) })
                {
                    if (candidate is not null && Directory.Exists(candidate) && IsSafeFolder(candidate))
                        folders.Add(candidate);
                }
            }
        }

        var unique = folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (unique.Count == 0)
            return 0;
        return files.MoveToRecycleBin(unique) ? unique.Count : 0;
    }

    /// <summary>Programın kurulu olduğu ya da olabileceği klasörler (artık var olmasalar da).</summary>
    internal static IEnumerable<string> AppFolders(InstalledApp app)
    {
        if (app.InstallLocation is { Length: > 3 } location && IsSafeFolder(location))
            yield return Path.GetFullPath(location);
        foreach (var root in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData })
        {
            foreach (var name in CandidateNames(app.Name))
                yield return Path.Combine(Environment.GetFolderPath(root), name);
        }
    }

    /// <summary>"7-Zip 23.01 (x64)" → "7-Zip 23.01 (x64)", "7-Zip 23.01" ve "7-Zip". Çok kısa ya da genel adlar elenir.</summary>
    internal static IEnumerable<string> CandidateNames(string displayName)
    {
        var names = new List<string> { displayName };
        // Sadece parantez ve sürüm numarasından kesilir; "-" kesilmez ("VS Code - Insiders" kararlı sürümle karışmasın).
        var cut = displayName.IndexOf('(');
        var firstDigit = displayName.Select((c, i) => (c, i)).FirstOrDefault(x => char.IsDigit(x.c) && x.i > 0 && displayName[x.i - 1] == ' ').i;
        foreach (var end in new[] { cut, firstDigit })
        {
            if (end > 0)
                names.Add(displayName[..end].Trim());
        }
        return names.Where(n => n.Length >= 3 && !GenericNames.Contains(n) && n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly HashSet<string> GenericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft", "Microsoft Corporation", "Windows", "Common Files", "Google", "Intel", "NVIDIA", "AMD", "Programs",
        "Packages", "Temp", "Microsoft Visual C++", "Driver", "Update", "Software", "System", "Default", "Users", "App",
    };

    /// <summary>Program klasörünün kendisi ya da Windows/kişisel klasörler asla aday değildir.</summary>
    internal static bool IsSafeFolder(string path)
    {
        var guard = new WindowsCleaningPlatform().Guard;
        var full = Path.GetFullPath(path).TrimEnd('\\');
        var forbidden = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Common Files"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Common Files"),
        };
        return guard.CanDelete(full)
            && !forbidden.Contains(full, StringComparer.OrdinalIgnoreCase)
            && !full.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> RemoveLeftoversAsync(InstalledApp app, IReadOnlyList<Leftover> leftovers, CancellationToken cancellationToken = default)
    {
        var ok = true;
        var appFolders = AppFolders(app).ToList();
        foreach (var entry in leftovers.Where(l => l.Kind != LeftoverKind.Folder && !l.RequiresAdmin))
            ok &= OrphanEntries.Remove(entry, appFolders);
        var adminEntries = leftovers.Where(l => l.Kind != LeftoverKind.Folder && l.RequiresAdmin).ToList();
        leftovers = leftovers.Where(l => l.Kind == LeftoverKind.Folder).ToList();
        var userFolders = leftovers.Where(l => !l.IsRegistry && !l.RequiresAdmin).Select(l => l.Path).ToList();
        if (userFolders.Count > 0)
            ok &= files.MoveToRecycleBin(userFolders);
        foreach (var key in leftovers.Where(l => l.IsRegistry && l.Path.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase)))
            ok &= DeleteUserKey(key.Path);

        var admin = leftovers.Where(l => !l.IsRegistry && l.RequiresAdmin).Select(l => l.Path).ToList();
        if (admin.Count == 0 && adminEntries.Count == 0)
            return ok;

        var requestPath = Path.Combine(Path.GetTempPath(), "MOP", $"leftovers-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(requestPath)!);
        await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(new LeftoverRequest { Paths = admin, AppFolders = appFolders, Entries = adminEntries }, ProgramsJsonContext.Default.LeftoverRequest), cancellationToken);
        try
        {
            return ok && await elevation.RunElevatedAsync(LeftoversCommand, [requestPath], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            File.Delete(requestPath);
        }
    }

    /// <summary>Yetkili süreçte çalışır: her yolu yeniden doğrular, sadece güvenli program klasörlerini taşır.</summary>
    public static int RemoveElevated(string requestPath, IFileActions files)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), ProgramsJsonContext.Default.LeftoverRequest);
        var safe = request?.Paths.Where(p => Directory.Exists(p) && IsSafeFolder(p)).ToList() ?? [];
        Log.Info($"Removing {safe.Count} leftover folders (requested {request?.Paths.Count ?? 0}).");
        // Klasörler güvenli program klasörü olmalı; kayıtlar yeniden doğrulanır (hedef yok ve bu klasörlerde).
        var folders = request?.AppFolders.Where(f => IsSafeFolder(f) || !Directory.Exists(f)).Where(f => Path.IsPathFullyQualified(f) && f.Length > 3).ToList() ?? [];
        var entriesOk = (request?.Entries ?? []).Aggregate(true, (ok, e) => OrphanEntries.Remove(e, folders) && ok);
        return (safe.Count == 0 || files.MoveToRecycleBin(safe)) && entriesOk ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private static bool DeleteUserKey(string path)
    {
        var sub = path[5..];
        if (sub.Split('\\').Length < 2 || !sub.StartsWith(@"Software\", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(sub, throwOnMissingSubKey: false);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<AppUpdate>?> ListUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var extraTask = ExtraPackageManagers.ListUpdatesAsync(cancellationToken);
        var (exitCode, output) = await RunWingetAsync(["upgrade", "--accept-source-agreements", "--disable-interactivity"], null, cancellationToken);
        Log.Info($"winget upgrade list exited with {exitCode}.");
        var extra = await extraTask;
        if (exitCode == -1 && extra.Count == 0)
            return null;
        var winget = exitCode == -1 ? [] : WingetParser.ParseUpgrades(output);
        return [.. winget, .. extra];
    }

    /// <summary>winget bir "uygulama takma adı"dır; arama yolunda olmayabilir, bu yüzden tam yolu denenir.</summary>
    private static string WingetPath()
    {
        var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(alias) ? alias : "winget.exe";
    }

    public async Task<IReadOnlySet<string>?> ListInstalledIdsAsync(CancellationToken cancellationToken = default)
    {
        var (exitCode, output) = await RunWingetAsync(["list", "--accept-source-agreements", "--disable-interactivity"], null, cancellationToken);
        return exitCode == -1 ? null : WingetParser.ParseIds(output);
    }

    public async Task<IReadOnlyList<WingetSearchResult>?> SearchWingetAsync(string query, CancellationToken cancellationToken = default)
    {
        var q = query.Trim();
        if (q.Length < 2)
            return [];
        var (exitCode, output) = await RunWingetAsync(
            ["search", "--query", q, "--accept-source-agreements", "--disable-interactivity", "-n", "30"],
            null, cancellationToken);
        return exitCode == -1 ? null : WingetParser.ParseSearch(output);
    }

    public async Task<bool> InstallAsync(string wingetId, Action<string> output, CancellationToken cancellationToken = default)
    {
        Log.Info($"Installing {wingetId} with winget.");
        var (exitCode, _) = await RunWingetAsync(
            ["install", "--id", wingetId, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"],
            output, cancellationToken);
        return exitCode == 0;
    }

    public async Task<bool> UpgradeAsync(string? id, Action<string> output, CancellationToken cancellationToken = default)
    {
        string[] args = id is null
            ? ["upgrade", "--all", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"]
            : ["upgrade", "--id", id, "--exact", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"];
        var (exitCode, _) = await RunWingetAsync(args, output, cancellationToken);
        return exitCode == 0;
    }

    public Task<bool> UpgradeAsync(AppUpdate update, Action<string> output, CancellationToken cancellationToken = default) =>
        string.Equals(update.Source, "winget", StringComparison.OrdinalIgnoreCase)
            ? UpgradeAsync(update.Id, output, cancellationToken)
            : ExtraPackageManagers.UpgradeAsync(update, output, cancellationToken);

    private static async Task<(int ExitCode, string Output)> RunWingetAsync(string[] arguments, Action<string>? output, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(WingetPath())
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // Konsolu olmayan bir süreçten çağrıldığında winget UTF-8 yazar (konsoldan çağrılınca OEM kod sayfası).
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(startInfo)!;
            var text = new StringBuilder();
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken)) is not null)
            {
                text.AppendLine(line);
                // İlerleme karakterleri (- \ | /) ve boş satırlar atlanır.
                var clean = line.Split('\r').Last().Trim();
                if (clean.Length > 1)
                    output?.Invoke(clean);
            }
            await process.WaitForExitAsync(cancellationToken);
            return (process.ExitCode, text.ToString());
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Warn($"winget could not start: {ex.Message}");
            return (-1, "");
        }
    }
}
