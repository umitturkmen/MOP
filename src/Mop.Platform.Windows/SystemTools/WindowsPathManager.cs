using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.SystemTools;

namespace Mop.Platform.Windows.SystemTools;

internal sealed record PathSaveRequest(IReadOnlyList<string> Entries);

[JsonSerializable(typeof(PathSaveRequest))]
internal sealed partial class PathJsonContext : JsonSerializerContext;

public sealed partial class WindowsPathManager(IElevation? elevation, string? backupDir = null) : IPathManager
{
    public const string ElevatedCommandName = "path";

    private const string UserEnvKey = @"Environment";
    private const string SystemEnvKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";

    public static string DefaultBackupDir => Path.Combine(AppPaths.DataDir, "backups", "path");

    private readonly string _backupDir = backupDir ?? DefaultBackupDir;

    public IReadOnlyList<PathEntry> Load(PathScope scope)
    {
        var raw = ReadRaw(scope);
        return PathEditor.Parse(raw);
    }

    public async Task<bool> SaveAsync(PathScope scope, IReadOnlyList<string> entries, CancellationToken cancellationToken = default)
    {
        var clean = entries.Select(e => e.Trim()).Where(PathEditor.IsValidEntry).ToList();

        if (scope == PathScope.User || elevation is null || elevation.IsElevated)
            return SaveHere(scope, clean, _backupDir);

        var tempFile = Path.Combine(Path.GetTempPath(), $"mop-path-{Guid.NewGuid():N}.json");
        try
        {
            var json = JsonSerializer.Serialize(new PathSaveRequest(clean), PathJsonContext.Default.PathSaveRequest);
            await File.WriteAllTextAsync(tempFile, json, cancellationToken);
            return await elevation.RunElevatedAsync(ElevatedCommandName, [tempFile], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            try { File.Delete(tempFile); } catch { }
        }
    }

    /// <summary>Yetkili süreçte: yalnızca sistem PATH'ini doğrulanmış girdilerle günceller, önce yedek alır.</summary>
    public static int ApplyElevated(string requestPath)
    {
        var req = JsonSerializer.Deserialize(File.ReadAllText(requestPath), PathJsonContext.Default.PathSaveRequest);
        if (req is null)
            return ElevatedCommand.Failed;
        foreach (var entry in req.Entries)
        {
            if (!PathEditor.IsValidEntry(entry))
                return ElevatedCommand.Failed;
        }
        return SaveHere(PathScope.System, req.Entries, DefaultBackupDir) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private static string ReadRaw(PathScope scope)
    {
        var root = scope == PathScope.User ? Registry.CurrentUser : Registry.LocalMachine;
        var subKey = scope == PathScope.User ? UserEnvKey : SystemEnvKey;
        using var key = root.OpenSubKey(subKey, writable: false);
        return key?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
    }

    private static bool SaveHere(PathScope scope, IReadOnlyList<string> entries, string backupDir)
    {
        try
        {
            var original = ReadRaw(scope);
            Directory.CreateDirectory(backupDir);
            var backupPath = Path.Combine(backupDir, $"{scope.ToString().ToLowerInvariant()}-path-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(backupPath, original);

            var formatted = PathEditor.Format(entries);
            var root = scope == PathScope.User ? Registry.CurrentUser : Registry.LocalMachine;
            var subKey = scope == PathScope.User ? UserEnvKey : SystemEnvKey;
            using var key = root.OpenSubKey(subKey, writable: true) ?? root.CreateSubKey(subKey);
            key.SetValue("Path", formatted, RegistryValueKind.ExpandString);

            BroadcastEnvironmentChange();
            Log.Info($"{scope} PATH saved ({entries.Count} entries). Backup: {backupPath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Error($"Saving {scope} PATH failed.", ex);
            return false;
        }
    }

    private static void BroadcastEnvironmentChange()
    {
        const nint hwndBroadcast = 0xFFFF;
        const uint wmSettingChange = 0x001A;
        const uint smtoAbortIfHung = 0x0002;
        _ = SendMessageTimeoutW(hwndBroadcast, wmSettingChange, 0, "Environment", smtoAbortIfHung, 2000, out _);
    }

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SendMessageTimeoutW(
        nint hWnd,
        uint msg,
        nuint wParam,
        string lParam,
        uint flags,
        uint timeout,
        out nuint result);
}
