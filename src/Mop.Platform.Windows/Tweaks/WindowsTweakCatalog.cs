using System.Text.Json;
using Mop.Core.Logging;
using Mop.Core.Tweaks;

namespace Mop.Platform.Windows.Tweaks;

/// <summary>Win11Debloat'ın registry tabanlı ayarları: bu Windows sürümünde geçerli olanlar, TR/EN metinleriyle.</summary>
public static class WindowsTweakCatalog
{
    public sealed record Category(string Id, string Label);

    public static (IReadOnlyList<Category> Categories, IReadOnlyList<TweakDefinition> Tweaks) Load(string language, int build)
    {
        using var features = JsonDocument.Parse(Read("Features.json"));
        using var texts = JsonDocument.Parse(Read(language == "tr" ? "Texts_tr.json" : "Texts_en.json"));
        using var categoryTexts = JsonDocument.Parse(Read(language == "tr" ? "Categories_tr.json" : "Categories_en.json"));
        using var defaults = JsonDocument.Parse(Read("DefaultSettings.json"));

        var recommended = defaults.RootElement.GetProperty("Settings").EnumerateArray()
            .Where(s => s.GetProperty("Value").ValueKind == JsonValueKind.True)
            .Select(s => s.GetProperty("Name").GetString()!)
            .ToHashSet(StringComparer.Ordinal);

        // Features.json kategorileri adıyla anar; kimliğe çevrilir.
        var categoryIds = features.RootElement.GetProperty("Categories").EnumerateArray()
            .ToDictionary(c => c.GetProperty("Name").GetString()!, c => c.GetProperty("CategoryId").GetString()!);
        var categories = categoryIds.Values
            .Select(id => new Category(id, categoryTexts.RootElement.TryGetProperty(id, out var t) && t.TryGetProperty("Label", out var l) ? l.GetString()! : id))
            .ToList();

        var tweaks = new List<TweakDefinition>();
        foreach (var feature in features.RootElement.GetProperty("Features").EnumerateArray())
        {
            var id = feature.GetProperty("FeatureId").GetString()!;
            var applyFile = Str(feature, "RegistryKey");
            var category = Str(feature, "Category");
            if (applyFile is null || category is null || !categoryIds.TryGetValue(category, out var categoryId))
                continue;
            if (Int(feature, "MinVersion") is { } min && build < min || Int(feature, "MaxVersion") is { } max && build > max)
                continue; // Bu Windows sürümünde geçerli değil.

            IReadOnlyList<RegOperation> apply;
            IReadOnlyList<RegOperation>? undo = null;
            try
            {
                apply = RegFile.Parse(Read($"Apply.{applyFile}"));
                if (Str(feature, "RegistryUndoKey") is { } undoFile && TryRead($"Undo.{undoFile}") is { } undoText)
                    undo = RegFile.Parse(undoText);
            }
            catch (Exception ex) when (ex is FormatException or InvalidOperationException)
            {
                Log.Warn($"Tweak {id} skipped: {ex.Message}");
                continue;
            }
            if (apply.Count == 0)
                continue;

            texts.RootElement.GetProperty("Features").TryGetProperty(id, out var text);
            tweaks.Add(new TweakDefinition
            {
                Id = id,
                Category = categoryId,
                Label = text.ValueKind == JsonValueKind.Object && text.TryGetProperty("Label", out var label) ? label.GetString()! : id,
                Description = text.ValueKind == JsonValueKind.Object && text.TryGetProperty("ToolTip", out var tip) ? tip.GetString() : null,
                Apply = apply,
                Undo = undo,
                RequiresReboot = feature.TryGetProperty("RequiresReboot", out var reboot) && reboot.ValueKind == JsonValueKind.True,
                Recommended = recommended.Contains(id),
                Priority = Int(feature, "Priority") ?? int.MaxValue,
            });
        }
        AddMopTweaks(language, categories, tweaks);
        return (categories.Where(c => tweaks.Any(t => t.Category == c.Id)).ToList(), tweaks);
    }

    /// <summary>MOP'un kendi ayarları (HAGS, MPO, UAC, Office/NVIDIA telemetrisi, Edge): Data/Mop/Tweaks.json.</summary>
    private static void AddMopTweaks(string language, List<Category> categories, List<TweakDefinition> tweaks)
    {
        using var stream = typeof(WindowsTweakCatalog).Assembly.GetManifestResourceStream("Mop.MopTweaks.json")
            ?? throw new InvalidOperationException("Missing MOP tweak resource.");
        using var json = JsonDocument.Parse(stream);
        var lang = language == "tr" ? "tr" : "en";
        foreach (var category in json.RootElement.GetProperty("Categories").EnumerateArray())
        {
            var after = categories.FindIndex(c => c.Id == Str(category, "After"));
            categories.Insert(after + 1, new Category(Str(category, "Id")!, Str(category, lang)!));
        }
        var registry = new WindowsTweakRegistry();
        foreach (var tweak in json.RootElement.GetProperty("Tweaks").EnumerateArray())
        {
            var text = tweak.GetProperty(lang);
            var apply = RegFile.Parse(Str(tweak, "Apply")!);
            var undo = RegFile.Parse(Str(tweak, "Undo")!);
            // Servis ayarları bu bilgisayarda olmayan servis için anahtar oluşturmaz.
            if (tweak.TryGetProperty("OnlyExistingKeys", out var only) && only.GetBoolean())
            {
                apply = apply.Where(o => registry.KeyExists(o.Key)).ToList();
                undo = undo.Where(o => registry.KeyExists(o.Key)).ToList();
                if (apply.Count == 0)
                    continue;
            }
            tweaks.Add(new TweakDefinition
            {
                Id = Str(tweak, "Id")!,
                Category = Str(tweak, "Category")!,
                Label = text[0].GetString()!,
                Description = text[1].GetString(),
                Apply = apply,
                Undo = undo,
                RequiresReboot = tweak.GetProperty("RequiresReboot").GetBoolean(),
                Recommended = tweak.GetProperty("Recommended").GetBoolean(),
                Priority = int.MaxValue,
            });
        }
    }

    private static string? Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Int(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private static string Read(string name) => TryRead(name) ?? throw new InvalidOperationException($"Missing tweak resource {name}");

    private static string? TryRead(string name)
    {
        using var stream = typeof(WindowsTweakCatalog).Assembly.GetManifestResourceStream($"Mop.Tweaks.{name}");
        if (stream is null)
            return null;
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd().TrimStart('\uFEFF');
    }
}
