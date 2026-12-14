using System.Text.Json;
using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

/// <summary>EXE "--elevated" ile başlatıldığında arayüz açılmadan buradaki komut çalışır.</summary>
public static class ElevatedHost
{
    public static int Run(IReadOnlyList<string> args)
    {
        var command = args.Count > 0 ? args[0] : "";
        Log.Info($"Elevated host started: '{command}'.");
        try
        {
            return command switch
            {
                ElevatedCommand.SelfTest => WindowsSystemInfo.IsElevated() ? ElevatedCommand.Ok : ElevatedCommand.NotElevated,
                CleanupService.ElevatedCommandName when args.Count == 3 => Clean(args[1], args[2]),
                _ => ElevatedCommand.UnknownCommand,
            };
        }
        catch (Exception ex)
        {
            Log.Error($"Elevated command '{command}' failed.", ex);
            return ElevatedCommand.Failed;
        }
    }

    /// <summary>
    /// İstek dosyasında yalnızca katalogdaki seçenek anahtarları vardır; yol ya da komut yoktur.
    /// Yani dosyayı değiştiren biri en fazla MOP'un kendi temizleyicilerinden birini seçebilir.
    /// </summary>
    private static int Clean(string requestPath, string reportPath)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), CleanupJsonContext.Default.CleanRequest);
        if (request is null)
            return ElevatedCommand.Failed;

        var service = new CleanupService(new WindowsCleaningPlatform(), elevation: null);
        var report = service.CleanByKeys(request.OptionKeys);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, CleanupJsonContext.Default.CleanReport));
        return ElevatedCommand.Ok;
    }
}
