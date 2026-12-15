using System.Text.RegularExpressions;

namespace Mop.Core.Hardware;

public enum CheckResult
{
    Pass,
    Fail,
    Unknown,
}

/// <summary>Windows 11 gereksinimlerini değerlendirmek için toplanan bilgiler; okunamayan alanlar null.</summary>
public sealed record CompatibilityInput(
    string Cpu,
    int Cores,
    int MaxClockMhz,
    bool Is64Bit,
    bool? Sse42,
    long RamBytes,
    long? SystemDiskBytes,
    bool? Uefi,
    bool? SecureBoot,
    string? TpmVersion);

/// <param name="Value">Ölçülen değer (ör. "2.0", "16 GB"); arayüz metne çevirir.</param>
public sealed record CompatibilityCheck(string Id, CheckResult Result, string? Value = null);

/// <summary>
/// WhyNotWin11'in kontrolleri: TPM 2.0, UEFI ve Güvenli Önyükleme, desteklenen işlemci nesli,
/// 2 çekirdek ve 1 GHz, SSE4.2 (24H2'den beri), 4 GB bellek, 64 GB sistem diski.
/// </summary>
public static partial class Win11Compatibility
{
    private const long Gib = 1L << 30;

    public static IReadOnlyList<CompatibilityCheck> Evaluate(CompatibilityInput input) =>
    [
        new("tpm", input.TpmVersion is null ? CheckResult.Unknown
            : input.TpmVersion.StartsWith('2') ? CheckResult.Pass : CheckResult.Fail, input.TpmVersion),
        new("uefi", Known(input.Uefi)),
        // Kapalı Güvenli Önyükleme kurulumu engellemez ama BIOS'tan açılmalıdır; bu yüzden "bilinmiyor".
        new("secure_boot", input.SecureBoot switch { true => CheckResult.Pass, false when input.Uefi == true => CheckResult.Unknown, false => CheckResult.Fail, null => CheckResult.Unknown }),
        new("cpu", CpuGeneration(input.Cpu), input.Cpu),
        new("cpu_cores", input.Cores >= 2 && input.MaxClockMhz >= 1000 && input.Is64Bit ? CheckResult.Pass : CheckResult.Fail),
        new("sse42", Known(input.Sse42)),
        new("ram", input.RamBytes >= 3.5 * Gib ? CheckResult.Pass : CheckResult.Fail),
        new("disk", input.SystemDiskBytes is not { } disk ? CheckResult.Unknown : disk >= 60 * Gib ? CheckResult.Pass : CheckResult.Fail),
    ];

    private static CheckResult Known(bool? value) => value switch
    {
        true => CheckResult.Pass,
        false => CheckResult.Fail,
        null => CheckResult.Unknown,
    };

    /// <summary>Intel 8. nesil ve AMD Zen+ (Ryzen 2000) ve üstü. Tanınmayan işlemci için Unknown.</summary>
    public static CheckResult CpuGeneration(string cpu)
    {
        if (cpu.Contains("Core(TM) Ultra", StringComparison.OrdinalIgnoreCase) || UltraRegex().IsMatch(cpu)
            || cpu.Contains("Ryzen AI", StringComparison.OrdinalIgnoreCase))
            return CheckResult.Pass;

        if (IntelRegex().Match(cpu) is { Success: true } intel)
        {
            var digits = intel.Groups["model"].Value;
            var suffix = intel.Groups["suffix"].Value;
            // 5 hane (10700, 12400) ve 4 haneli 10./11. nesil mobil (1035G1, 1165G7): ilk iki hane nesildir.
            var generation = digits.Length == 5 || (digits[0] == '1' && suffix.StartsWith('G'))
                ? int.Parse(digits[..2], System.Globalization.CultureInfo.InvariantCulture)
                : digits[0] - '0';
            return generation >= 8 ? CheckResult.Pass : CheckResult.Fail;
        }

        if (RyzenRegex().Match(cpu) is { Success: true } ryzen)
        {
            var series = ryzen.Groups["series"].Value[0] - '0';
            var suffix = ryzen.Groups["suffix"].Value;
            if (series >= 3)
                return CheckResult.Pass;
            // Ryzen 2000'in G ve U modelleri hâlâ ilk Zen mimarisidir.
            return series == 2 && !suffix.StartsWith('G') && !suffix.StartsWith('U') ? CheckResult.Pass : CheckResult.Fail;
        }

        return CheckResult.Unknown;
    }

    [GeneratedRegex(@"\bi[3579]-(?<model>\d{4,5})(?<suffix>[A-Z]*)", RegexOptions.CultureInvariant)]
    private static partial Regex IntelRegex();

    [GeneratedRegex(@"\bCore\s+Ultra\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex UltraRegex();

    [GeneratedRegex(@"\b(?:Ryzen\s+(?:Threadripper\s+)?(?:PRO\s+)?(?:[3579]\s+)?(?:PRO\s+)?)(?<series>\d)\d{3}(?<suffix>[A-Z]*)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RyzenRegex();
}
