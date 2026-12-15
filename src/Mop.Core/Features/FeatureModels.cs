namespace Mop.Core.Features;

public enum FeatureState
{
    Enabled,
    Disabled,

    /// <summary>Bu Windows sürümünde yok (ör. Home'da Hyper-V).</summary>
    Unavailable,
}

/// <summary>
/// Kullanıcının tek anahtarla açıp kapattığı Windows bileşeni.
/// Names'in hepsi açıksa özellik açık sayılır; Extras sürüme göre bulunmayabilir ve hatası işi durdurmaz.
/// </summary>
public sealed record WindowsFeature(string Id, IReadOnlyList<string> Names, IReadOnlyList<string> Extras, bool RecommendOff = false)
{
    /// <summary>Onarım altyapısında bu değişikliği yapan gizli görevin kimliği.</summary>
    public static string TaskId(string id, bool enable) => $"feature.{(enable ? "on" : "off")}.{id}";

    /// <param name="installStates">Win32_OptionalFeature.InstallState: 1 açık, 2 kapalı, 3 yok.</param>
    public FeatureState StateIn(IReadOnlyDictionary<string, int> installStates)
    {
        var states = new List<int>();
        foreach (var name in Names)
        {
            if (!installStates.TryGetValue(name, out var state) || state == 3)
                return FeatureState.Unavailable;
            states.Add(state);
        }
        return states.All(s => s == 1) ? FeatureState.Enabled : FeatureState.Disabled;
    }
}

public interface IFeatureInventory
{
    IReadOnlyList<WindowsFeature> Catalog { get; }

    /// <summary>Özellik adı → kurulum durumu; okunamazsa null.</summary>
    Task<IReadOnlyDictionary<string, int>?> ReadStatesAsync(CancellationToken cancellationToken = default);
}
