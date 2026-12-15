namespace Mop.Core.Hardware;

public sealed record GpuInfo(string Name, string? DriverVersion);

public sealed record DiskInfo(string Name, string? MediaType, string? BusType, long SizeBytes, string? Health);

public sealed record BatteryInfo(string Name, int? ChargePercent);

public sealed record HardwareSummary(
    string Cpu,
    int Cores,
    int Threads,
    int MaxClockMhz,
    long RamBytes,
    long FreeRamBytes,
    string? Board,
    string? Bios,
    DateTime? BootTime,
    IReadOnlyList<GpuInfo> Gpus,
    IReadOnlyList<DiskInfo> Disks,
    IReadOnlyList<BatteryInfo> Batteries);

/// <summary>Bir diskin SMART/güvenilirlik sayaçları (Windows depolama API'si; CrystalDiskInfo'nun temel değerleri).</summary>
public sealed record DiskHealth(
    string Name,
    int? Temperature,
    int? TemperatureMax,
    int? WearPercent,
    long? PowerOnHours,
    long? ReadErrors,
    long? WriteErrors,
    long? StartStopCycles);

public interface IHardwareInfo
{
    Task<HardwareSummary?> GetSummaryAsync(CancellationToken cancellationToken = default);

    /// <summary>Yönetici yetkisi ister (tek Windows onayı). Okunamadıysa null.</summary>
    Task<IReadOnlyList<DiskHealth>?> GetDiskHealthAsync(CancellationToken cancellationToken = default);

    /// <summary>Windows 11 gereksinimleri için TPM, önyükleme ve işlemci bilgileri; yönetici yetkisi istemez.</summary>
    Task<CompatibilityInput> GetCompatibilityInputAsync(HardwareSummary summary, CancellationToken cancellationToken = default);

    /// <summary>Windows'un pil raporunu oluşturur ve yolunu döndürür; pil yoksa null.</summary>
    Task<string?> CreateBatteryReportAsync(CancellationToken cancellationToken = default);
}
