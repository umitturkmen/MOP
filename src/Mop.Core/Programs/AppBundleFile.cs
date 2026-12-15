using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mop.Core.Programs;

public sealed record WingetSearchResult(string Name, string Id, string Version);

public sealed class AppBundle
{
    public int SchemaVersion { get; set; } = 1;
    public List<string> WingetIds { get; set; } = [];

    public static string Serialize(IEnumerable<string> wingetIds)
    {
        var bundle = new AppBundle
        {
            WingetIds = wingetIds
                .Select(id => id.Trim())
                .Where(id => id.Length > 0 && !id.Contains(' '))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
        return JsonSerializer.Serialize(bundle, AppBundleJsonContext.Default.AppBundle);
    }

    public static IReadOnlyList<string>? Deserialize(string json)
    {
        try
        {
            var bundle = JsonSerializer.Deserialize(json, AppBundleJsonContext.Default.AppBundle);
            return bundle?.WingetIds
                .Select(id => id.Trim())
                .Where(id => id.Length > 0 && !id.Contains(' '))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppBundle))]
internal sealed partial class AppBundleJsonContext : JsonSerializerContext;
