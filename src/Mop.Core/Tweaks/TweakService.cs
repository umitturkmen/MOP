using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;

namespace Mop.Core.Tweaks;

/// <summary>Yetkili sürece giden istek: sadece ayar kimlikleri.</summary>
public sealed class TweakRequest
{
    public List<string> Apply { get; set; } = [];
    public List<string> Revert { get; set; } = [];
}

[JsonSerializable(typeof(TweakRequest))]
public sealed partial class TweakRequestJsonContext : JsonSerializerContext;

public enum TweakOutcome
{
    Succeeded,
    Failed,
    Declined,
}

/// <summary>Ayarları uygular/geri alır; HKLM'ye dokunan varsa tek bir Windows onayıyla yetkili süreçte yapar (önce geri yükleme noktası).</summary>
public sealed class TweakService(IReadOnlyList<TweakDefinition> tweaks, TweakEngine engine, IElevation? elevation)
{
    public const string ElevatedCommandName = "tweaks";

    public IReadOnlyList<TweakDefinition> Tweaks { get; } = tweaks;

    /// <summary>null: normal kullanıcı yetkisiyle okunamıyor.</summary>
    public bool? IsApplied(TweakDefinition tweak) => engine.IsApplied(tweak);

    public async Task<TweakOutcome> RunAsync(TweakRequest request, CancellationToken cancellationToken = default)
    {
        var all = request.Apply.Concat(request.Revert).Select(Find).ToList();
        if (elevation is null || elevation.IsElevated || !all.Any(t => t.RequiresAdmin))
            return RunHere(request) ? TweakOutcome.Succeeded : TweakOutcome.Failed;

        var path = Path.Combine(Path.GetTempPath(), "MOP", $"tweaks-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(request, TweakRequestJsonContext.Default.TweakRequest), cancellationToken);
        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, [path], cancellationToken) == ElevatedCommand.Ok
                ? TweakOutcome.Succeeded : TweakOutcome.Failed;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TweakOutcome.Declined;
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Bu süreçte uygular (yetkili süreç de bunu çağırır).</summary>
    public bool RunHere(TweakRequest request)
    {
        var ok = true;
        foreach (var id in request.Apply)
            ok &= Try(() => engine.Apply(Find(id)));
        foreach (var id in request.Revert)
            ok &= Try(() => engine.Revert(Find(id)));
        return ok;
    }

    private TweakDefinition Find(string id) => Tweaks.Single(t => t.Id == id);

    private static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException or InvalidOperationException)
        {
            Logging.Log.Warn($"Tweak operation failed: {ex.Message}");
            return false;
        }
    }
}
