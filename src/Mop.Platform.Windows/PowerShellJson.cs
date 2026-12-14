using System.Diagnostics;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Mop.Platform.Windows;

/// <summary>Windows PowerShell'den nesneleri JSON olarak alır (UTF-8, dilden bağımsız).</summary>
internal static class PowerShellJson
{
    public static async Task<T?> RunAsync<T>(string script, JsonTypeInfo<T> type, CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command",
                     "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + script })
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var json = (await output).Trim();
        if (process.ExitCode != 0 || json.Length == 0)
        {
            Mop.Core.Logging.Log.Warn($"PowerShell failed ({process.ExitCode}): {(await error).Trim()}");
            return default;
        }
        return System.Text.Json.JsonSerializer.Deserialize(json, type);
    }

    public static string Quote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}

internal sealed record AppxPackage(string Name, string PackageFullName, string? Version, string? InstallLocation, string? Publisher);

internal sealed record ScheduledTaskInfo(string Name, string Path, string? State, string? Author, string? Execute, string? Arguments);

[JsonSerializable(typeof(AppxPackage[]))]
[JsonSerializable(typeof(ScheduledTaskInfo[]))]
internal sealed partial class PowerShellJsonContext : JsonSerializerContext;
