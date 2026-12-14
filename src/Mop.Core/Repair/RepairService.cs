using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Core.Repair;

/// <summary>Platformun sunduğu onarım görevleri ve ayar kontrolleri.</summary>
public interface IRepairPlatform
{
    IReadOnlyList<RepairTask> Tasks { get; }

    IReadOnlyList<TweakCheck> TweakChecks { get; }

    /// <summary>Riskli işlerden önce otomatik çalışan geri yükleme noktası görevi.</summary>
    RepairTask RestorePoint { get; }
}

/// <summary>Yetkili sürece giden istek: sadece görev kimlikleri, komut gitmez.</summary>
public sealed class RepairRequest
{
    public List<string> TaskIds { get; set; } = [];
    public List<string> TweakIds { get; set; } = [];
    public bool CreateRestorePoint { get; set; }
}

[JsonSerializable(typeof(RepairRequest))]
public sealed partial class RepairJsonContext : JsonSerializerContext;

public enum RepairOutcome
{
    Succeeded,
    Failed,
    Declined,
}

public sealed class RepairService(IRepairPlatform platform, IElevation? elevation)
{
    public const string ElevatedCommandName = "repair";

    public IRepairPlatform Platform { get; } = platform;

    /// <summary>
    /// Yetki istemeyen görevler bu süreçte çalışır (ör. Explorer'ı yeniden başlatan simge önbelleği
    /// yönetici olarak açılmasın); kalanlar tek bir Windows onayıyla yetkili süreçte çalışır.
    /// </summary>
    public async Task<RepairOutcome> RunAsync(RepairRequest request, Action<string> output, CancellationToken cancellationToken = default)
    {
        var elevated = elevation is null || elevation.IsElevated;
        var local = new RepairRequest
        {
            TaskIds = request.TaskIds.Where(id => elevated || !Find(id).RequiresAdmin).ToList(),
            TweakIds = elevated ? request.TweakIds : [],
            CreateRestorePoint = elevated && request.CreateRestorePoint,
        };
        var remote = new RepairRequest
        {
            TaskIds = request.TaskIds.Except(local.TaskIds).ToList(),
            TweakIds = request.TweakIds.Except(local.TweakIds).ToList(),
            CreateRestorePoint = request.CreateRestorePoint && !local.CreateRestorePoint,
        };

        var ok = await RunStepsAsync(local, output, cancellationToken);
        if (remote.TaskIds.Count == 0 && remote.TweakIds.Count == 0 && !remote.CreateRestorePoint)
            return ok ? RepairOutcome.Succeeded : RepairOutcome.Failed;

        var outcome = await RunElevatedAsync(remote, output, cancellationToken);
        return outcome == RepairOutcome.Succeeded && !ok ? RepairOutcome.Failed : outcome;
    }

    private RepairTask Find(string id) => Platform.Tasks.Single(t => t.Id == id);

    /// <summary>Yetkili süreçte çalışır: adımları çalıştırıp çıktıyı dosyaya yazar.</summary>
    public bool RunToFile(RepairRequest request, string outputPath)
    {
        using var writer = new StreamWriter(new FileStream(outputPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false))
        {
            AutoFlush = true,
        };
        var gate = new Lock();
        return RunStepsAsync(request, line =>
        {
            lock (gate)
                writer.WriteLine(line);
        }, CancellationToken.None).GetAwaiter().GetResult();
    }

    private async Task<bool> RunStepsAsync(RepairRequest request, Action<string> output, CancellationToken cancellationToken)
    {
        if (request.CreateRestorePoint)
        {
            // Başarısız olsa da devam edilir (Windows günde bir noktaya izin verebilir).
            await RepairRunner.RunAsync(Platform.RestorePoint.Steps.Select(s => s with { ContinueOnError = true }), output, cancellationToken);
        }

        var ok = true;
        foreach (var id in request.TaskIds)
        {
            var task = Find(id);
            Log.Info($"Repair task '{id}' started.");
            ok &= await RepairRunner.RunAsync(task.Steps, output, cancellationToken);
        }
        foreach (var id in request.TweakIds)
        {
            var check = Platform.TweakChecks.Single(c => c.Id == id);
            Log.Info($"Tweak repair '{id}' started.");
            ok &= await RepairRunner.RunAsync(check.Fix, output, cancellationToken);
        }
        return ok;
    }

    private async Task<RepairOutcome> RunElevatedAsync(RepairRequest request, Action<string> output, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(Path.GetTempPath(), "MOP");
        Directory.CreateDirectory(folder);
        var id = Guid.NewGuid().ToString("N");
        var requestPath = Path.Combine(folder, $"repair-{id}.json");
        var outputPath = Path.Combine(folder, $"repair-{id}.log");
        await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(request, RepairJsonContext.Default.RepairRequest), cancellationToken);
        await File.WriteAllTextAsync(outputPath, "", cancellationToken);

        try
        {
            using var tailCancel = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var tail = TailAsync(outputPath, output, tailCancel.Token);
            int exitCode;
            try
            {
                exitCode = await elevation!.RunElevatedAsync(ElevatedCommandName, [requestPath, outputPath], cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return RepairOutcome.Declined;
            }
            finally
            {
                await tailCancel.CancelAsync();
                await tail;
            }
            return exitCode == ElevatedCommand.Ok ? RepairOutcome.Succeeded : RepairOutcome.Failed;
        }
        finally
        {
            File.Delete(requestPath);
            File.Delete(outputPath);
        }
    }

    /// <summary>Yetkili sürecin yazdığı çıktıyı canlı olarak arayüze aktarır.</summary>
    private static async Task TailAsync(string path, Action<string> output, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var pending = new StringBuilder();
        while (true)
        {
            var chunk = await reader.ReadToEndAsync(CancellationToken.None);
            if (chunk.Length > 0)
            {
                pending.Append(chunk);
                var text = pending.ToString();
                var lastBreak = text.LastIndexOf('\n');
                if (lastBreak >= 0)
                {
                    foreach (var line in text[..lastBreak].Split('\n'))
                        output(line.TrimEnd('\r'));
                    pending.Clear().Append(text[(lastBreak + 1)..]);
                }
            }
            if (cancellationToken.IsCancellationRequested)
                break;
            try
            {
                await Task.Delay(250, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Son kez okuyup çık.
            }
        }
        if (pending.Length > 0)
            output(pending.ToString());
    }
}
