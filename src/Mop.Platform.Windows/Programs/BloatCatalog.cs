using System.Text.Json;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>Win11Debloat'ın önceden yüklü uygulama listesi: öneri, ad ve açıklama.</summary>
public static class BloatCatalog
{
    public sealed record Entry(BloatRating Rating, string? FriendlyName, string? Description);

    private static readonly Lazy<Dictionary<string, Entry>> Entries = new(() => Load(Mop.Core.Localization.Loc.Language));

    /// <summary>Paket adına (ör. Microsoft.BingNews) göre kayıt; yoksa null.</summary>
    public static Entry? Find(string packageName) => Entries.Value.GetValueOrDefault(packageName);

    internal static Dictionary<string, Entry> Load(string language)
    {
        using var apps = JsonDocument.Parse(Read("Apps.json"));
        using var names = JsonDocument.Parse(Read(language == "tr" ? "Apps_tr.json" : "Apps_en.json"));
        var result = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var app in apps.RootElement.GetProperty("Apps").EnumerateArray())
        {
            var ids = app.GetProperty("AppId") is { ValueKind: JsonValueKind.Array } array
                ? array.EnumerateArray().Select(e => e.GetString()!).ToList()
                : [app.GetProperty("AppId").GetString()!];
            var rating = app.TryGetProperty("Recommendation", out var r) ? r.GetString() switch
            {
                "safe" => BloatRating.Safe,
                "unsafe" => BloatRating.Unsafe,
                _ => BloatRating.Optional,
            } : BloatRating.Optional;

            string? friendly = null, description = null;
            if (names.RootElement.TryGetProperty(ids[0], out var text))
            {
                friendly = text.TryGetProperty("FriendlyName", out var f) ? f.GetString() : null;
                description = text.TryGetProperty("Description", out var d) ? d.GetString() : null;
            }
            foreach (var id in ids)
                result[id] = new Entry(rating, friendly, description);
        }
        return result;
    }

    private static string Read(string name)
    {
        using var stream = typeof(BloatCatalog).Assembly.GetManifestResourceStream($"Mop.Win11Debloat.{name}")
            ?? throw new InvalidOperationException($"Missing resource {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().TrimStart('\uFEFF');
    }
}
