using Mop.Core.Logging;

namespace Mop.Core.Cleaning;

/// <summary>Programla gelen CleanerML tanımlarını (BleachBit + MOP'un kendi tanımları) yükler.</summary>
public static class CleanerCatalog
{
    private const string ResourcePrefix = "Mop.Cleaners.";

    private static readonly HashSet<string> Browsers = new(StringComparer.Ordinal)
    {
        "google_chrome", "chromium", "brave", "microsoft_edge", "firefox", "opera", "vivaldi", "librewolf",
        "waterfox", "palemoon", "seamonkey", "internet_explorer", "safari_windows", "zen", "helium",
    };

    private static readonly HashSet<string> Developer = new(StringComparer.Ordinal)
    {
        "android_studio", "vscode", "python", "java", "docker", "claude", "vim", "octave", "tortoisesvn",
    };

    private static readonly HashSet<string> SystemIds = new(StringComparer.Ordinal)
    {
        "windows_explorer", "windows_defender", "windows_media_player", "paint", "wordpad",
    };

    /// <summary>Gömülü tüm tanımların adları (testler için).</summary>
    public static IEnumerable<string> ResourceNames =>
        typeof(CleanerCatalog).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal));

    public static IReadOnlyList<CleanerDefinition> Load(ICleaningPlatform platform)
    {
        var cleaners = new List<CleanerDefinition>();
        foreach (var name in ResourceNames.Order(StringComparer.Ordinal))
        {
            using var stream = typeof(CleanerCatalog).Assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            CleanerDefinition? cleaner;
            try
            {
                cleaner = CleanerMlReader.Parse(reader.ReadToEnd(), platform.OsName);
            }
            catch (Exception ex) when (ex is FormatException or System.Xml.XmlException)
            {
                Log.Warn($"Cleaner definition {name} is invalid and was skipped: {ex.Message}");
                continue;
            }
            if (cleaner is null)
                continue;

            if (Browsers.Contains(cleaner.Id))
                cleaner.Category = CleanerCategory.Browser;
            else if (Developer.Contains(cleaner.Id))
                cleaner.Category = CleanerCategory.Developer;
            else if (SystemIds.Contains(cleaner.Id))
                cleaner.Category = CleanerCategory.System;

            foreach (var option in cleaner.Options)
            {
                option.Key = $"{cleaner.Id}/{option.Id}";
                option.RequiresAdmin |= NeedsAdmin(option, platform);
            }
            cleaners.Add(cleaner);
        }
        return cleaners;
    }

    private static bool NeedsAdmin(CleanerOption option, ICleaningPlatform platform) =>
        option.Actions.Any(action => action.Command switch
        {
            "delete" => action.Paths.SelectMany(platform.Expander.Expand).Any(platform.RequiresAdmin),
            "winreg" => action.Paths.Any(platform.RegistryRequiresAdmin),
            _ => false,
        });
}
