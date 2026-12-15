using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Core.Cleaning;

/// <summary>Yetkili sürece giden istek: sadece katalogdaki seçenek anahtarları gider, yol gitmez.</summary>
public sealed class CleanRequest
{
    public List<string> OptionKeys { get; set; } = [];
}

[JsonSerializable(typeof(CleanRequest))]
[JsonSerializable(typeof(CleanReport))]
public sealed partial class CleanupJsonContext : JsonSerializerContext;

/// <summary>
/// Temizliğin tamamı: hangi temizleyicilerin gösterileceği, analiz ve silme.
/// Yönetici gerektiren seçenekler, uygulama yetkili değilse ayrı bir süreçte (UAC) temizlenir.
/// </summary>
public sealed class CleanupService
{
    public const string ElevatedCommandName = "clean";

    private readonly ICleaningPlatform _platform;
    private readonly IElevation? _elevation;
    private readonly CleanupScanner _scanner;
    private readonly CleanupExecutor _executor;

    public CleanupService(ICleaningPlatform platform, IElevation? elevation)
    {
        _platform = platform;
        _elevation = elevation;
        _scanner = new CleanupScanner(platform);
        _executor = new CleanupExecutor(platform);
        _cleaners = new Lazy<IReadOnlyList<CleanerDefinition>>(LoadCleaners);
    }

    private Lazy<IReadOnlyList<CleanerDefinition>> _cleaners;

    /// <summary>Gömülü tanımlar ve (indirildiyse) Winapp2; ilk kullanımda yüklenir, Winapp2 algılaması birkaç saniye sürebilir.</summary>
    public IReadOnlyList<CleanerDefinition> Cleaners => _cleaners.Value;

    /// <summary>Winapp2 dosyası değişince bir sonraki analizde yeniden okunur.</summary>
    public void ReloadCatalog() => _cleaners = new Lazy<IReadOnlyList<CleanerDefinition>>(LoadCleaners);

    private IReadOnlyList<CleanerDefinition> LoadCleaners()
    {
        var cleaners = CleanerCatalog.Load(_platform).ToList();
        if (File.Exists(AppPaths.Winapp2File))
        {
            try
            {
                cleaners.AddRange(Winapp2Reader.Parse(File.ReadAllText(AppPaths.Winapp2File), _platform,
                    key => Localization.Loc.TryT($"cleanup.winapp2.{key}") ?? key));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Logging.Log.Warn($"Winapp2.ini could not be read: {ex.Message}");
            }
        }
        return cleaners;
    }

    /// <summary>Bu bilgisayarda gösterilecek temizleyiciler: sistem temizleyicileri her zaman, diğerleri kuruluysa.</summary>
    public IReadOnlyList<CleanerDefinition> Detected() =>
        Cleaners.Where(c => c.Category == CleanerCategory.System || _scanner.IsDetected(c)).ToList();

    public static bool IsRunning(CleanerDefinition cleaner) =>
        cleaner.RunningProcesses.Any(name =>
        {
            var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name));
            var running = processes.Length > 0;
            foreach (var process in processes)
                process.Dispose();
            return running;
        });

    public async Task<IReadOnlyList<OptionScanResult>> AnalyzeAsync(
        IReadOnlyList<(CleanerDefinition Cleaner, CleanerOption Option)> options,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var results = new OptionScanResult[options.Count];
        await Parallel.ForAsync(0, options.Count, new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2),
        }, (i, ct) =>
        {
            var (cleaner, option) = options[i];
            progress?.Report(cleaner.Label);
            results[i] = _scanner.Scan(cleaner, option, ct);
            return ValueTask.CompletedTask;
        });

        // Aynı dosya iki seçenekte birden çıkarsa (ör. Gradle önbelleği) sadece ilkinde sayılır.
        var seen = new HashSet<string>(_platform.CaseInsensitivePaths ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var result in results)
            result.Files.RemoveAll(f => !seen.Add(f.Path));

        return results;
    }

    /// <summary>Analiz sonuçlarını siler. Yönetici gerekenler için kullanıcıdan Windows onayı istenir.</summary>
    public async Task<CleanReport> CleanAsync(IReadOnlyList<OptionScanResult> scans, CancellationToken cancellationToken = default)
    {
        var elevated = _elevation?.IsElevated ?? true;
        var local = scans.Where(s => elevated || !s.Option.RequiresAdmin).ToList();
        var remote = scans.Where(s => !elevated && s.Option.RequiresAdmin).ToList();

        var report = await Task.Run(() => _executor.Execute(local, cancellationToken), cancellationToken);
        if (remote.Count > 0 && _elevation is not null)
            report.Add(await CleanElevatedAsync(remote.Select(s => s.Option.Key), cancellationToken));
        return report;
    }

    /// <summary>Yetkili süreçte çalışır: verilen seçenekleri yeniden analiz eder ve siler.</summary>
    public CleanReport CleanByKeys(IEnumerable<string> optionKeys, CancellationToken cancellationToken = default)
    {
        var wanted = optionKeys.ToHashSet(StringComparer.Ordinal);
        var scans = Cleaners
            .SelectMany(c => c.Options.Select(o => (Cleaner: c, Option: o)))
            .Where(x => wanted.Contains(x.Option.Key))
            .Select(x => _scanner.Scan(x.Cleaner, x.Option, cancellationToken))
            .ToList();
        return _executor.Execute(scans, cancellationToken);
    }

    private async Task<CleanReport> CleanElevatedAsync(IEnumerable<string> optionKeys, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(Path.GetTempPath(), "MOP");
        Directory.CreateDirectory(folder);
        var id = Guid.NewGuid().ToString("N");
        var requestPath = Path.Combine(folder, $"clean-{id}.json");
        var reportPath = Path.Combine(folder, $"clean-{id}.report.json");
        try
        {
            await File.WriteAllTextAsync(requestPath,
                JsonSerializer.Serialize(new CleanRequest { OptionKeys = optionKeys.ToList() }, CleanupJsonContext.Default.CleanRequest),
                cancellationToken);

            int exitCode;
            try
            {
                exitCode = await _elevation!.RunElevatedAsync(ElevatedCommandName, [requestPath, reportPath], cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new CleanReport { ElevationDeclined = true };
            }

            if (exitCode != ElevatedCommand.Ok || !File.Exists(reportPath))
            {
                Log.Warn($"Elevated cleanup failed with exit code {exitCode}.");
                return new CleanReport();
            }
            return JsonSerializer.Deserialize(await File.ReadAllTextAsync(reportPath, cancellationToken), CleanupJsonContext.Default.CleanReport)
                ?? new CleanReport();
        }
        finally
        {
            File.Delete(requestPath);
            File.Delete(reportPath);
        }
    }
}
