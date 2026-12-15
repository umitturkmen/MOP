using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Cleaning;
using Mop.Core.Tweaks;

namespace Mop.Core.Profiles;

public enum ProfilePreset
{
    Minimal,
    Standard,
    Advanced,
}

public sealed class MopProfile
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public List<string> CleanupOptions { get; set; } = [];
    public List<string> PrivacyTweaks { get; set; } = [];
    public List<string> RepairTasks { get; set; } = [];

    public static string Serialize(MopProfile profile) =>
        JsonSerializer.Serialize(profile, ProfileJsonContext.Default.MopProfile);

    public static MopProfile? Deserialize(string json)
    {
        try
        {
            var profile = JsonSerializer.Deserialize(json, ProfileJsonContext.Default.MopProfile);
            if (profile is null)
                return null;
            profile.CleanupOptions ??= [];
            profile.PrivacyTweaks ??= [];
            profile.RepairTasks ??= [];
            return profile;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(MopProfile))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext;

/// <summary>Hazır Minimal / Standart / Gelişmiş profillerini mevcut kataloglara göre oluşturur.</summary>
public static class BuiltInProfiles
{
    private static readonly HashSet<string> MinimalCleanKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "mop_windows.tmp",
        "mop_windows.windows_tmp",
        "mop_windows.thumbnails",
        "mop_windows.error_reports",
    };

    public static MopProfile Build(
        ProfilePreset preset,
        IEnumerable<CleanerDefinition> cleaners,
        IEnumerable<TweakDefinition> tweaks)
    {
        var cleanerList = cleaners.ToList();
        var tweakList = tweaks.ToList();

        return preset switch
        {
            ProfilePreset.Minimal => new MopProfile
            {
                Name = "Minimal",
                CleanupOptions = cleanerList
                    .SelectMany(c => c.Options.Select(o => (Key: $"{c.Id}.{o.Id}", Option: o)))
                    .Where(x => MinimalCleanKeys.Contains(x.Key))
                    .Select(x => x.Key)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                PrivacyTweaks = tweakList
                    .Where(t => t.Recommended && string.Equals(t.Category, "telemetry", StringComparison.OrdinalIgnoreCase))
                    .Select(t => t.Id)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                RepairTasks = ["restore_point", "dns_flush"],
            },
            ProfilePreset.Standard => new MopProfile
            {
                Name = "Standard",
                CleanupOptions = cleanerList
                    .SelectMany(c => c.Options.Where(o => o.Risk == CleanerRisk.Safe).Select(o => $"{c.Id}.{o.Id}"))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                PrivacyTweaks = tweakList
                    .Where(t => t.Recommended)
                    .Select(t => t.Id)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                RepairTasks = ["restore_point", "dns_flush", "icon_cache", "windows_update"],
            },
            ProfilePreset.Advanced => new MopProfile
            {
                Name = "Advanced",
                CleanupOptions = cleanerList
                    .SelectMany(c => c.Options
                        .Where(o => o.Risk == CleanerRisk.Safe ||
                                    (c.Category is CleanerCategory.System or CleanerCategory.Developer &&
                                     !string.Equals(o.Id, "recycle_bin", StringComparison.OrdinalIgnoreCase)))
                        .Select(o => $"{c.Id}.{o.Id}"))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                PrivacyTweaks = tweakList
                    .Where(t => t.Recommended ||
                                t.Category is "telemetry" or "ai" or "ads" or "privacy")
                    .Select(t => t.Id)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                RepairTasks = ["restore_point", "system_files", "dns_flush", "icon_cache", "windows_update", "component_cleanup"],
            },
            _ => new MopProfile(),
        };
    }
}
