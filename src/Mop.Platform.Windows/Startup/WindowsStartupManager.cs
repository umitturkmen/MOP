using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Startup;
using Mop.Platform.Windows.Programs;

namespace Mop.Platform.Windows.Startup;

/// <summary>Yetkili sürece giden istek: sadece öğenin kimliği; yetkili süreç öğeyi kendisi yeniden bulur.</summary>
public sealed class StartupRequest
{
    public string Key { get; set; } = "";
    public bool Enabled { get; set; }
}

[JsonSerializable(typeof(StartupRequest))]
public sealed partial class StartupJsonContext : JsonSerializerContext;

/// <summary>
/// Başlangıç öğeleri: Run anahtarları, Başlangıç klasörleri ve Microsoft dışı zamanlanmış görevler.
/// Aç/kapat Görev Yöneticisi'nin yöntemiyle yapılır (StartupApproved); hiçbir şey silinmez.
/// </summary>
public sealed class WindowsStartupManager(IElevation? elevation) : IStartupManager
{
    public const string ElevatedCommandName = "startup";

    private const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    public IReadOnlyList<StartupItem> List()
    {
        var items = new List<StartupItem>();
        AddRunKey(items, RegistryHive.CurrentUser, RegistryView.Registry64, StartupSource.RunUser);
        AddRunKey(items, RegistryHive.LocalMachine, RegistryView.Registry64, StartupSource.RunMachine);
        AddRunKey(items, RegistryHive.LocalMachine, RegistryView.Registry32, StartupSource.RunMachine32);
        AddFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupSource.FolderUser);
        AddFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupSource.FolderCommon);
        items.AddRange(ListTasks());
        return items;
    }

    private static void AddRunKey(List<StartupItem> items, RegistryHive hive, RegistryView view, StartupSource source)
    {
        using var root = RegistryKey.OpenBaseKey(hive, view);
        using var run = root.OpenSubKey(Run);
        if (run is null)
            return;
        foreach (var name in run.GetValueNames().Where(n => n.Length > 0))
        {
            var command = run.GetValue(name)?.ToString() ?? "";
            var file = UninstallCommand.Split(command).FileName;
            items.Add(new StartupItem(name, source, command, IsApproved(source, name),
                RequiresAdmin: hive == RegistryHive.LocalMachine,
                FilePath: File.Exists(file) ? file : null,
                Publisher: Publisher(file)));
        }
    }

    private static void AddFolder(List<StartupItem> items, string folder, StartupSource source)
    {
        if (!Directory.Exists(folder))
            return;
        foreach (var file in Directory.EnumerateFiles(folder).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
        {
            var name = Path.GetFileName(file);
            items.Add(new StartupItem(Path.GetFileNameWithoutExtension(file), source, file, IsApproved(source, name),
                RequiresAdmin: source == StartupSource.FolderCommon, FilePath: file, Publisher: Publisher(file)));
        }
    }

    private static IEnumerable<StartupItem> ListTasks()
    {
        const string script =
            "ConvertTo-Json -Compress -InputObject @(Get-ScheduledTask | Where-Object { $_.TaskPath -notlike '\\Microsoft\\*' } | " +
            "ForEach-Object { $a = $_.Actions | Select-Object -First 1; [pscustomobject]@{ Name=$_.TaskName; Path=$_.TaskPath; " +
            "State=[string]$_.State; Author=$_.Author; Execute=$a.Execute; Arguments=$a.Arguments } })";
        var tasks = PowerShellJson.RunAsync(script, PowerShellJsonContext.Default.ScheduledTaskInfoArray).GetAwaiter().GetResult() ?? [];
        return tasks.Select(t =>
        {
            var file = t.Execute is null ? null : Environment.ExpandEnvironmentVariables(t.Execute.Trim('"'));
            return new StartupItem(t.Name, StartupSource.ScheduledTask, $"{t.Execute} {t.Arguments}".Trim(),
                Enabled: t.State != "Disabled", RequiresAdmin: true,
                FilePath: file is not null && File.Exists(file) ? file : null,
                Publisher: Publisher(file) ?? t.Author, TaskPath: t.Path);
        });
    }

    public async Task<bool> SetEnabledAsync(StartupItem item, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!item.RequiresAdmin || elevation is null || elevation.IsElevated)
            return Apply(item, enabled);

        var requestPath = Path.Combine(Path.GetTempPath(), "MOP", $"startup-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(requestPath)!);
        await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(new StartupRequest { Key = item.Key, Enabled = enabled }, StartupJsonContext.Default.StartupRequest), cancellationToken);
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

    /// <summary>Yetkili süreçte: istenen öğeyi listeden yeniden bulur (dosyadan gelen komut çalıştırılmaz).</summary>
    public int ApplyElevated(string requestPath)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), StartupJsonContext.Default.StartupRequest);
        var item = List().FirstOrDefault(i => i.Key == request?.Key);
        return item is not null && Apply(item, request!.Enabled) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private static bool Apply(StartupItem item, bool enabled)
    {
        Log.Info($"Startup item '{item.Name}' ({item.Source}) -> {(enabled ? "enabled" : "disabled")}.");
        try
        {
            if (item.Source == StartupSource.ScheduledTask)
                return SetTask(item, enabled);

            var (hive, sub, valueName) = ApprovalLocation(item);
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.CreateSubKey(sub, writable: true);
            key.SetValue(valueName, StartupApproved.Encode(enabled, DateTime.UtcNow), RegistryValueKind.Binary);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Warn($"Could not change startup item '{item.Name}': {ex.Message}");
            return false;
        }
    }

    private static bool SetTask(StartupItem item, bool enabled)
    {
        var verb = enabled ? "Enable-ScheduledTask" : "Disable-ScheduledTask";
        var script = $"$ErrorActionPreference='Stop'; {verb} -TaskPath {PowerShellJson.Quote(item.TaskPath ?? "\\")} -TaskName {PowerShellJson.Quote(item.Name)} | Out-Null; ConvertTo-Json @()";
        return PowerShellJson.RunAsync(script, PowerShellJsonContext.Default.ScheduledTaskInfoArray).GetAwaiter().GetResult() is not null;
    }

    private static bool IsApproved(StartupSource source, string valueName)
    {
        var (hive, sub, _) = ApprovalLocation(new StartupItem(valueName, source, "", true, false));
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = root.OpenSubKey(sub);
        return StartupApproved.IsEnabled(key?.GetValue(valueName) as byte[]);
    }

    private static (RegistryHive Hive, string SubKey, string ValueName) ApprovalLocation(StartupItem item) => item.Source switch
    {
        StartupSource.RunUser => (RegistryHive.CurrentUser, $@"{Approved}\Run", item.Name),
        StartupSource.RunMachine => (RegistryHive.LocalMachine, $@"{Approved}\Run", item.Name),
        StartupSource.RunMachine32 => (RegistryHive.LocalMachine, $@"{Approved}\Run32", item.Name),
        // Klasör öğelerinde değer adı dosya adıdır (uzantıyla).
        StartupSource.FolderUser => (RegistryHive.CurrentUser, $@"{Approved}\StartupFolder", Path.GetFileName(item.Command) is { Length: > 0 } f ? f : item.Name),
        StartupSource.FolderCommon => (RegistryHive.LocalMachine, $@"{Approved}\StartupFolder", Path.GetFileName(item.Command) is { Length: > 0 } f ? f : item.Name),
        _ => throw new ArgumentOutOfRangeException(nameof(item)),
    };

    private static string? Publisher(string? file)
    {
        if (file is null || !File.Exists(file) || !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return null;
        try
        {
            return FileVersionInfo.GetVersionInfo(file).CompanyName?.Trim() is { Length: > 0 } company ? company : null;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
