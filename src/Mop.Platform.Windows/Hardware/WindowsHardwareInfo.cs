using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.Hardware;
using Mop.Core.Logging;

namespace Mop.Platform.Windows.Hardware;

internal sealed record SummaryDto(
    string? Cpu, int Cores, int Threads, int MaxClockMhz, long RamBytes, long FreeRamKb, string? Board, string? Bios, string? BootTime,
    GpuDto[]? Gpus, DiskDto[]? Disks, BatteryDto[]? Batteries);

internal sealed record GpuDto(string? Name, string? DriverVersion);

internal sealed record DiskDto(string? FriendlyName, string? MediaType, string? BusType, long Size, string? HealthStatus);

internal sealed record BatteryDto(string? Name, int? EstimatedChargeRemaining);

[JsonSerializable(typeof(SummaryDto))]
[JsonSerializable(typeof(DiskHealth[]))]
internal sealed partial class HardwareJsonContext : JsonSerializerContext;

/// <summary>Windows'un kendi yönetim arayüzleri (CIM/WMI, Storage) ile donanım bilgisi; sürücü kurmaz.</summary>
public sealed class WindowsHardwareInfo(IElevation? elevation) : IHardwareInfo
{
    public const string SmartCommand = "smart";

    private const string SummaryScript =
        "$os=Get-CimInstance Win32_OperatingSystem; $cs=Get-CimInstance Win32_ComputerSystem; " +
        "$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1; $b=Get-CimInstance Win32_BaseBoard; $bios=Get-CimInstance Win32_BIOS; " +
        "[pscustomobject]@{ Cpu=$cpu.Name.Trim(); Cores=[int]$cpu.NumberOfCores; Threads=[int]$cpu.NumberOfLogicalProcessors; MaxClockMhz=[int]$cpu.MaxClockSpeed; " +
        "RamBytes=[long]$cs.TotalPhysicalMemory; FreeRamKb=[long]$os.FreePhysicalMemory; Board=(\"$($b.Manufacturer) $($b.Product)\").Trim(); " +
        "Bios=(\"$($bios.Manufacturer) $($bios.SMBIOSBIOSVersion)\").Trim(); BootTime=$os.LastBootUpTime.ToString('o'); " +
        "Gpus=@(Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion); " +
        "Disks=@(Get-PhysicalDisk | Select-Object FriendlyName,@{n='MediaType';e={[string]$_.MediaType}},@{n='BusType';e={[string]$_.BusType}},@{n='Size';e={[long]$_.Size}},@{n='HealthStatus';e={[string]$_.HealthStatus}}); " +
        "Batteries=@(Get-CimInstance Win32_Battery | Select-Object Name,@{n='EstimatedChargeRemaining';e={[int]$_.EstimatedChargeRemaining}}) } | ConvertTo-Json -Depth 4 -Compress";

    private const string HealthScript =
        "ConvertTo-Json -Compress -InputObject @(Get-PhysicalDisk | ForEach-Object { $r = $_ | Get-StorageReliabilityCounter; " +
        "[pscustomobject]@{ Name=$_.FriendlyName; Temperature=$r.Temperature; TemperatureMax=$r.TemperatureMax; WearPercent=$r.Wear; " +
        "PowerOnHours=$r.PowerOnHours; ReadErrors=$r.ReadErrorsTotal; WriteErrors=$r.WriteErrorsTotal; StartStopCycles=$r.StartStopCycleCount } })";

    public async Task<HardwareSummary?> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var dto = await PowerShellJson.RunAsync(SummaryScript, HardwareJsonContext.Default.SummaryDto, cancellationToken);
        if (dto is null)
            return null;
        return new HardwareSummary(
            dto.Cpu ?? "?", dto.Cores, dto.Threads, dto.MaxClockMhz, dto.RamBytes, dto.FreeRamKb * 1024, Blank(dto.Board), Blank(dto.Bios),
            DateTime.TryParse(dto.BootTime, null, System.Globalization.DateTimeStyles.RoundtripKind, out var boot) ? boot : null,
            (dto.Gpus ?? []).Select(g => new GpuInfo(g.Name ?? "?", g.DriverVersion)).ToList(),
            (dto.Disks ?? []).Select(d => new DiskInfo(d.FriendlyName ?? "?", d.MediaType, d.BusType, d.Size, d.HealthStatus)).ToList(),
            (dto.Batteries ?? []).Select(b => new BatteryInfo(b.Name ?? "?", b.EstimatedChargeRemaining)).ToList());
    }

    public async Task<CompatibilityInput> GetCompatibilityInputAsync(HardwareSummary summary, CancellationToken cancellationToken = default) =>
        new(summary.Cpu, summary.Cores, summary.MaxClockMhz, Environment.Is64BitOperatingSystem, Win11Probe.Sse42(), summary.RamBytes,
            Win11Probe.SystemDiskBytes(), Win11Probe.Uefi(), Win11Probe.SecureBoot(), await Win11Probe.TpmVersionAsync(cancellationToken));

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    public async Task<IReadOnlyList<DiskHealth>?> GetDiskHealthAsync(CancellationToken cancellationToken = default)
    {
        if (elevation is null || elevation.IsElevated)
            return await ReadHealthAsync(cancellationToken);

        var output = Path.Combine(Path.GetTempPath(), "MOP", $"smart-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        try
        {
            if (await elevation.RunElevatedAsync(SmartCommand, [output], cancellationToken) != ElevatedCommand.Ok || !File.Exists(output))
                return null;
            return JsonSerializer.Deserialize(await File.ReadAllTextAsync(output, cancellationToken), HardwareJsonContext.Default.DiskHealthArray);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            File.Delete(output);
        }
    }

    private static Task<DiskHealth[]?> ReadHealthAsync(CancellationToken cancellationToken) =>
        PowerShellJson.RunAsync(HealthScript, HardwareJsonContext.Default.DiskHealthArray, cancellationToken);

    /// <summary>Yetkili süreçte: SMART sayaçlarını okuyup dosyaya yazar.</summary>
    public static int WriteHealthElevated(string outputPath)
    {
        var health = ReadHealthAsync(CancellationToken.None).GetAwaiter().GetResult();
        if (health is null)
            return ElevatedCommand.Failed;
        File.WriteAllText(outputPath, JsonSerializer.Serialize(health, HardwareJsonContext.Default.DiskHealthArray));
        return ElevatedCommand.Ok;
    }

    public async Task<string?> CreateBatteryReportAsync(CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(Path.GetTempPath(), "MOP", "battery-report.html");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var startInfo = new ProcessStartInfo("powercfg.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "/batteryreport", "/output", path })
            startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo)!;
        await process.WaitForExitAsync(cancellationToken);
        Log.Info($"powercfg /batteryreport exited with {process.ExitCode}.");
        return process.ExitCode == 0 && File.Exists(path) ? path : null;
    }
}
