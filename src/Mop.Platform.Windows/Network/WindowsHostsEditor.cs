using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Network;

namespace Mop.Platform.Windows.Network;

internal sealed record HostsSaveRequest(IReadOnlyList<HostsEntry> Entries);

[JsonSerializable(typeof(HostsSaveRequest))]
internal sealed partial class HostsJsonContext : JsonSerializerContext;

public sealed class WindowsHostsEditor(IElevation? elevation, string? hostsPath = null, string? backupDir = null) : IHostsEditor
{
    public const string ElevatedCommandName = "hosts";

    public static string DefaultHostsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    public static string DefaultBackupDir => Path.Combine(AppPaths.DataDir, "backups", "hosts");

    private readonly string _hostsPath = hostsPath ?? DefaultHostsPath;
    private readonly string _backupDir = backupDir ?? DefaultBackupDir;

    public IReadOnlyList<HostsEntry> Load()
    {
        if (!File.Exists(_hostsPath))
            return [];
        try
        {
            return HostsFile.Parse(File.ReadAllText(_hostsPath, Encoding.UTF8));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"hosts file could not be read: {ex.Message}");
            return [];
        }
    }

    public async Task<bool> SaveAsync(IReadOnlyList<HostsEntry> entries, CancellationToken cancellationToken = default)
    {
        foreach (var entry in entries)
        {
            if (!HostsFile.IsValid(entry.Ip, entry.Hostname))
                return false;
        }

        if (elevation is null || elevation.IsElevated)
            return SaveHere(entries, _hostsPath, _backupDir);

        var tempFile = Path.Combine(Path.GetTempPath(), $"mop-hosts-{Guid.NewGuid():N}.json");
        try
        {
            var json = JsonSerializer.Serialize(new HostsSaveRequest(entries), HostsJsonContext.Default.HostsSaveRequest);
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

    /// <summary>Yetkili süreçte: yalnızca doğrulanmış hosts girdilerini kabul eder, önce yedek alır.</summary>
    public static int ApplyElevated(string requestPath)
    {
        var req = JsonSerializer.Deserialize(File.ReadAllText(requestPath), HostsJsonContext.Default.HostsSaveRequest);
        if (req is null)
            return ElevatedCommand.Failed;
        foreach (var entry in req.Entries)
        {
            if (!HostsFile.IsValid(entry.Ip, entry.Hostname))
                return ElevatedCommand.Failed;
        }
        return SaveHere(req.Entries, DefaultHostsPath, DefaultBackupDir) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    internal static bool SaveHere(IReadOnlyList<HostsEntry> entries, string hostsPath, string backupDir)
    {
        try
        {
            var original = File.Exists(hostsPath) ? File.ReadAllText(hostsPath, Encoding.UTF8) : "";
            Directory.CreateDirectory(backupDir);
            var backupPath = Path.Combine(backupDir, $"hosts-{DateTime.Now:yyyyMMdd-HHmmss}.bak");
            File.WriteAllText(backupPath, original, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var merged = HostsFile.Merge(original, entries);
            File.WriteAllText(hostsPath, merged, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Log.Info($"hosts saved ({entries.Count} entries). Backup: {backupPath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Saving hosts failed.", ex);
            return false;
        }
    }
}
