using System.Text.Json;
using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.Logging;
using Mop.Core.Repair;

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
                RepairService.ElevatedCommandName when args.Count == 3 => Repair(args[1], args[2]),
                Programs.WindowsAppInventory.LeftoversCommand when args.Count == 2 => Programs.WindowsAppInventory.RemoveElevated(args[1], new WindowsFileActions()),
                Startup.WindowsStartupManager.ElevatedCommandName when args.Count == 2 => new Startup.WindowsStartupManager(elevation: null).ApplyElevated(args[1]),
                Mop.Core.Tweaks.TweakService.ElevatedCommandName when args.Count == 2 => Tweaks(args[1]),
                Hardware.WindowsHardwareInfo.SmartCommand when args.Count == 2 => Hardware.WindowsHardwareInfo.WriteHealthElevated(args[1]),
                Network.WindowsNetworkTools.ElevatedCommandName when args.Count == 2 => Network.WindowsNetworkTools.ApplyElevated(args[1]),
                Network.WindowsHostsEditor.ElevatedCommandName when args.Count == 2 => Network.WindowsHostsEditor.ApplyElevated(args[1]),
                Network.WindowsAppFirewall.ElevatedCommandName when args.Count == 3 => Network.WindowsAppFirewall.ApplyElevated(args[1], args[2]),
                SystemTools.WindowsPathManager.ElevatedCommandName when args.Count == 2 => SystemTools.WindowsPathManager.ApplyElevated(args[1]),
                DiskAnalysis.WindowsMftReader.ElevatedCommandName when args.Count == 3 => DiskAnalysis.WindowsMftReader.ScanElevated(args[1], args[2]),
                DiskAnalysis.WindowsDeletedRecovery.ScanCommandName when args.Count == 3 => DiskAnalysis.WindowsDeletedRecovery.ScanDeletedElevated(args[1], args[2]),
                DiskAnalysis.WindowsDeletedRecovery.RecoverCommandName when args.Count == 4 => DiskAnalysis.WindowsDeletedRecovery.RecoverElevated(args[1], args[2], args[3]),
                Programs.EdgeRemover.ElevatedCommandName when args.Count == 1 => Programs.EdgeRemover.RemoveElevated(),
                Startup.WindowsContextMenu.ElevatedCommandName when args.Count == 2 => new Startup.WindowsContextMenu(elevation: null).ApplyElevated(args[1]),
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

        // Kullanıcının hariç tuttuğu klasörler ve korunan çerezler yetkili süreçte de geçerlidir.
        var settings = Mop.Core.Settings.AppSettings.Load(Mop.Core.AppPaths.SettingsFile);
        var service = new CleanupService(new WindowsCleaningPlatform(settings), elevation: null);
        var report = service.CleanByKeys(request.OptionKeys);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, CleanupJsonContext.Default.CleanReport));
        return ElevatedCommand.Ok;
    }

    /// <summary>Önce geri yükleme noktası, sonra kimliği verilen ayarlar (registry işlemleri programın içinden gelir).</summary>
    private static int Tweaks(string requestPath)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), Mop.Core.Tweaks.TweakRequestJsonContext.Default.TweakRequest);
        if (request is null)
            return ElevatedCommand.Failed;
        RepairRunner.RunAsync(new WindowsRepairPlatform().RestorePoint.Steps.Select(s => s with { ContinueOnError = true }), _ => { })
            .GetAwaiter().GetResult();
        return Mop.Platform.Windows.Tweaks.WindowsTweaks.CreateService(elevation: null).RunHere(request) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    /// <summary>İstekte sadece görev kimlikleri vardır; çalıştırılan komutlar programın içinden gelir.</summary>
    private static int Repair(string requestPath, string outputPath)
    {
        var request = JsonSerializer.Deserialize(File.ReadAllText(requestPath), RepairJsonContext.Default.RepairRequest);
        if (request is null)
            return ElevatedCommand.Failed;
        var service = new RepairService(new WindowsRepairPlatform(), elevation: null);
        return service.RunToFile(request, outputPath) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }
}
