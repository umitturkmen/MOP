using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>Steam kütüphanelerindeki oyunlar (libraryfolders.vdf ve appmanifest_*.acf); boyutlar Steam'in kendi kaydından.</summary>
internal static partial class SteamLibrary
{
    public static IReadOnlyList<InstalledApp> List()
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string steam)
            return [];
        var apps = new List<InstalledApp>();
        foreach (var library in Libraries(Path.GetFullPath(steam)))
        {
            var steamapps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(steamapps))
                continue;
            foreach (var manifest in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
            {
                try
                {
                    if (ParseManifest(File.ReadAllText(manifest), steamapps) is { } app)
                        apps.Add(app);
                }
                catch (IOException)
                {
                    // Steam dosyayı yazıyor olabilir; bir sonraki yenilemede görünür.
                }
            }
        }
        return apps.DistinctBy(a => a.Id).ToList();
    }

    internal static IEnumerable<string> Libraries(string steamPath)
    {
        yield return steamPath;
        var vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(vdf))
            yield break;
        foreach (Match match in PathRegex().Matches(File.ReadAllText(vdf)))
            yield return Path.GetFullPath(match.Groups[1].Value.Replace(@"\\", @"\", StringComparison.Ordinal));
    }

    internal static InstalledApp? ParseManifest(string acf, string steamapps)
    {
        string? Field(string name) => FieldRegex().Matches(acf).FirstOrDefault(m => m.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase))?.Groups[2].Value;
        var id = Field("appid");
        var name = Field("name");
        if (id is null || name is null || !id.All(char.IsDigit))
            return null;
        long? size = long.TryParse(Field("SizeOnDisk"), NumberStyles.None, CultureInfo.InvariantCulture, out var s) && s > 0 ? s : null;
        var installDir = Field("installdir");
        return new InstalledApp(
            Id: $"steam|{id}",
            Name: name,
            Source: AppSource.Steam,
            Publisher: "Steam",
            SizeBytes: size,
            InstallLocation: installDir is null ? null : Path.Combine(steamapps, "common", installDir),
            UninstallCommand: $"steam://uninstall/{id}");
    }

    [GeneratedRegex("\"path\"\\s+\"(.+?)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PathRegex();

    [GeneratedRegex("^\\s*\"(\\w+)\"\\s+\"(.*?)\"\\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex FieldRegex();

    [GeneratedRegex("^steam://uninstall/\\d+$", RegexOptions.CultureInvariant)]
    internal static partial Regex UninstallUrl();
}
