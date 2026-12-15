using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Startup;
using Mop.Platform.Windows.Programs;

namespace Mop.Platform.Windows.Startup;

/// <summary>
/// Programların sağ tık menüsüne eklediği öğeler. Komut öğeleri "LegacyDisable" değeriyle, kabuk uzantıları
/// Windows'un engelleme listesiyle kapatılır; ikisi de silmez ve geri açılabilir. Windows'un kendi öğeleri listelenmez.
/// </summary>
public sealed partial class WindowsContextMenu(IElevation? elevation) : IContextMenuManager
{
    public const string ElevatedCommandName = "contextmenu";
    private const string Blocked = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";

    private static readonly (ContextMenuScope Scope, string Class)[] Scopes =
    [
        (ContextMenuScope.Files, "*"),
        (ContextMenuScope.Folders, "Directory"),
        (ContextMenuScope.Folders, "Folder"),
        (ContextMenuScope.Background, @"Directory\Background"),
        (ContextMenuScope.Drives, "Drive"),
    ];

    public IReadOnlyList<ContextMenuItem> List()
    {
        var items = new List<ContextMenuItem>();
        foreach (var (scope, cls) in Scopes)
        {
            foreach (var (hive, admin) in new[] { (Registry.LocalMachine, true), (Registry.CurrentUser, false) })
                items.AddRange(Verbs(hive, admin, scope, cls));
        }
        items.AddRange(Handlers());
        return items.DistinctBy(i => i.Id).ToList();
    }

    private static IEnumerable<ContextMenuItem> Verbs(RegistryKey hive, bool admin, ContextMenuScope scope, string cls)
    {
        var path = $@"Software\Classes\{cls}\shell";
        using var shell = hive.OpenSubKey(path);
        foreach (var verb in shell?.GetSubKeyNames() ?? [])
        {
            using var key = shell!.OpenSubKey(verb);
            using var command = key?.OpenSubKey("command");
            if (key is null || command?.GetValue(null) is not string commandLine || IsWindowsFile(commandLine))
                continue;
            var name = Resolve(key.GetValue("MUIVerb") as string ?? key.GetValue(null) as string) ?? verb;
            yield return new ContextMenuItem($"verb|{(admin ? "HKLM" : "HKCU")}|{path}\\{verb}", name, scope, IsHandler: false,
                Enabled: key.GetValue("LegacyDisable") is null, RequiresAdmin: admin, commandLine);
        }
    }

    private static IEnumerable<ContextMenuItem> Handlers()
    {
        using var blocked = Registry.LocalMachine.OpenSubKey(Blocked);
        var blockedIds = blocked?.GetValueNames().ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        foreach (var (scope, cls) in Scopes)
        {
            using var handlers = Registry.ClassesRoot.OpenSubKey($@"{cls}\shellex\ContextMenuHandlers");
            foreach (var name in handlers?.GetSubKeyNames() ?? [])
            {
                using var key = handlers!.OpenSubKey(name);
                var clsid = Guid.TryParse(name, out _) ? name : key?.GetValue(null) as string;
                if (clsid is null || !Guid.TryParse(clsid, out var guid))
                    continue;
                clsid = guid.ToString("B").ToUpperInvariant();
                using var server = Registry.ClassesRoot.OpenSubKey($@"CLSID\{clsid}\InprocServer32");
                if (server?.GetValue(null) is not string dll || IsWindowsFile(dll))
                    continue;
                using var classKey = Registry.ClassesRoot.OpenSubKey($@"CLSID\{clsid}");
                var friendly = classKey?.GetValue(null) as string;
                // Anahtar adı GUID ise sınıfın adı, değilse anahtar adı (ör. "RecuvaShellExt") daha anlaşılırdır.
                var display = Guid.TryParse(name, out _) && !string.IsNullOrWhiteSpace(friendly) ? friendly : name;
                yield return new ContextMenuItem($"handler|{clsid}", display,
                    scope, IsHandler: true, Enabled: !blockedIds.Contains(clsid), RequiresAdmin: true, Environment.ExpandEnvironmentVariables(dll));
            }
        }
    }

    /// <summary>Komutun programı ya da uzantının DLL'i Windows klasöründeyse Windows'un kendi öğesidir.</summary>
    internal static bool IsWindowsFile(string commandOrPath)
    {
        var (file, _) = UninstallCommand.Split(Environment.ExpandEnvironmentVariables(commandOrPath));
        if (!Path.IsPathFullyQualified(file))
            return true; // "cmd.exe" gibi yolsuz komutlar Windows'tan gelir.
        return file.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"@shell32.dll,-8506" gibi kaynak metinlerini çözer, &amp; kısayol işaretini atar.</summary>
    private static string? Resolve(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (text.StartsWith('@'))
        {
            var buffer = new char[512];
            if (SHLoadIndirectString(text, buffer, (uint)buffer.Length, IntPtr.Zero) == 0)
                text = new string(buffer).TrimEnd('\0');
            else
                return null;
        }
        return text.Replace("&&", "\u0001", StringComparison.Ordinal).Replace("&", "", StringComparison.Ordinal).Replace("\u0001", "&", StringComparison.Ordinal).Trim();
    }

    public async Task<bool> SetEnabledAsync(ContextMenuItem item, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!item.RequiresAdmin || elevation is null || elevation.IsElevated)
            return Apply(item.Id, enabled);
        var requestPath = Path.Combine(Path.GetTempPath(), "MOP", $"contextmenu-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(requestPath)!);
        await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(new StartupRequest { Key = item.Id, Enabled = enabled }, StartupJsonContext.Default.StartupRequest), cancellationToken);
        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, [requestPath], cancellationToken) == ElevatedCommand.Ok;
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

    /// <summary>Yetkili süreçte: kimlik listede gerçekten var olan bir üçüncü parti öğeyse uygulanır.</summary>
    public int ApplyElevated(string requestPath)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), StartupJsonContext.Default.StartupRequest);
        return request is not null && Apply(request.Key, request.Enabled) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private bool Apply(string id, bool enabled)
    {
        if (List().FirstOrDefault(i => i.Id == id) is not { } item)
            return false;
        Log.Info($"Context menu item '{item.Name}' ({id}) -> {(enabled ? "enabled" : "disabled")}.");
        try
        {
            var parts = id.Split('|');
            if (item.IsHandler)
            {
                using var blocked = Registry.LocalMachine.CreateSubKey(Blocked, writable: true);
                if (enabled)
                    blocked.DeleteValue(parts[1], throwOnMissingValue: false);
                else
                    blocked.SetValue(parts[1], "Blocked by MOP");
                return true;
            }
            var hive = parts[1] == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
            using var key = hive.OpenSubKey(parts[2], writable: true);
            if (key is null)
                return false;
            if (enabled)
                key.DeleteValue("LegacyDisable", throwOnMissingValue: false);
            else
                key.SetValue("LegacyDisable", "");
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Warn($"Context menu item '{item.Name}' could not be changed: {ex.Message}");
            return false;
        }
    }

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHLoadIndirectString(string source, [Out] char[] output, uint outputSize, IntPtr reserved);
}
