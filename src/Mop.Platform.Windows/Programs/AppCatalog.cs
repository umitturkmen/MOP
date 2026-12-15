using System.Text.Json;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>winutil'in 241 uygulamalık kataloğu (MIT); kurulum winget ile yapılır.</summary>
public static class AppCatalog
{
    public static IReadOnlyList<CatalogApp> Load()
    {
        using var stream = typeof(AppCatalog).Assembly.GetManifestResourceStream("Mop.Winutil.applications.json")!;
        using var document = JsonDocument.Parse(stream);
        var apps = new List<CatalogApp>();
        foreach (var entry in document.RootElement.EnumerateObject())
        {
            var app = entry.Value;
            var winget = Text(app, "winget");
            if (winget is null or "na")
                continue;
            apps.Add(new CatalogApp(entry.Name, Text(app, "content") ?? entry.Name, Text(app, "category") ?? "Utilities",
                Text(app, "description"), winget, app.TryGetProperty("foss", out var foss) && foss.ValueKind == JsonValueKind.True, Text(app, "link")));
        }
        return apps.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
