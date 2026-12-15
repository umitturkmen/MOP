using System.Text;
using System.Text.RegularExpressions;

namespace Mop.Core.Cleaning;

/// <summary>
/// Winapp2.ini (CCleaner biçimi, CC BY-SA 4.0, github.com/MoscaDotTo/Winapp2) tanımlarını MOP temizleyicilerine çevirir.
/// Sadece bu bilgisayarda bulunan uygulamaların girişleri alınır; hepsi varsayılan olarak seçili gelmez.
/// Desteklenen anahtarlar: Detect, DetectFile, FileKey (RECURSE, REMOVESELF), RegKey, ExcludeKey, Warning, Section, LangSecRef.
/// </summary>
public static partial class Winapp2Reader
{
    public const string IdPrefix = "winapp2_";

    private static readonly Dictionary<string, string> SectionNames = new()
    {
        ["3021"] = "applications", ["3022"] = "internet", ["3023"] = "multimedia", ["3024"] = "utilities", ["3025"] = "windows",
    };

    public static IReadOnlyList<CleanerDefinition> Parse(string ini, ICleaningPlatform platform, Func<string, string> groupLabel)
    {
        var groups = new Dictionary<string, (string Label, List<CleanerOption> Options, bool Browser)>(StringComparer.Ordinal);
        foreach (var entry in Entries(ini))
        {
            if (!IsDetected(entry, platform) || ToOption(entry, platform) is not { } option)
                continue;
            var (groupId, label, browser) = Group(entry, groupLabel);
            if (!groups.TryGetValue(groupId, out var group))
                groups[groupId] = group = (label, [], browser);
            // Aynı adlı iki giriş olursa kimlik tekilleşir; sıra dosya sırasıdır, iki süreçte de aynıdır.
            var id = option.Id;
            for (var n = 2; group.Options.Any(o => o.Id == id); n++)
                id = $"{option.Id}_{n}";
            group.Options.Add(id == option.Id ? option : Clone(option, id));
        }

        return groups.Select(g =>
        {
            var cleaner = new CleanerDefinition
            {
                Id = IdPrefix + g.Key,
                Label = $"Winapp2: {g.Value.Label}",
                Category = g.Value.Browser ? CleanerCategory.Browser : CleanerCategory.Application,
                Options = g.Value.Options,
            };
            foreach (var option in cleaner.Options)
                option.Key = $"{cleaner.Id}/{option.Id}";
            return cleaner;
        }).ToList();
    }

    private sealed record Entry(string Name, List<(string Key, string Value)> Values)
    {
        public IEnumerable<string> All(string prefix) =>
            Values.Where(v => v.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && v.Key[prefix.Length..].All(char.IsDigit)).Select(v => v.Value);

        public string? One(string key) => Values.FirstOrDefault(v => v.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static IEnumerable<Entry> Entries(string ini)
    {
        Entry? current = null;
        foreach (var raw in ini.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
                continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (current is not null)
                    yield return current;
                current = new Entry(line[1..^1].Trim().TrimEnd('*').Trim(), []);
                continue;
            }
            var eq = line.IndexOf('=');
            if (current is not null && eq > 0)
                current.Values.Add((line[..eq].Trim(), line[(eq + 1)..].Trim()));
        }
        if (current is not null)
            yield return current;
    }

    private static (string Id, string Label, bool Browser) Group(Entry entry, Func<string, string> groupLabel)
    {
        if (entry.One("Section") is { Length: > 0 } section)
            return (Slug(section), section, section.Contains("Browser", StringComparison.OrdinalIgnoreCase));
        var reference = entry.One("LangSecRef") ?? "";
        if (SectionNames.TryGetValue(reference, out var key))
            return (key, groupLabel(key), false);
        return ("browsers", groupLabel("browsers"), true);
    }

    private static bool IsDetected(Entry entry, ICleaningPlatform platform)
    {
        var keys = entry.All("Detect").ToList();
        var files = entry.All("DetectFile").ToList();
        if (keys.Count == 0 && files.Count == 0)
            return true; // Algılama yoksa kurallar zaten var olan yollarla sınırlıdır.
        return keys.Any(k => platform.RegistryExists(k, null))
            || files.SelectMany(f => Paths(f, platform)).Any(p => Glob.Expand(p, platform.CaseInsensitivePaths).Any());
    }

    private static CleanerOption? ToOption(Entry entry, ICleaningPlatform platform)
    {
        var excludes = Excludes(entry, platform, out var registryExcluded);
        var actions = new List<CleanerAction>();
        foreach (var fileKey in entry.All("FileKey"))
        {
            var parts = fileKey.Split('|');
            var folder = parts[0].TrimEnd('\\');
            var patterns = (parts.Length > 1 ? parts[1] : "*").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var flag = parts.Length > 2 ? parts[2].ToUpperInvariant() : "";
            var roots = Paths(folder, platform);
            if (roots.Count == 0 || patterns.Length == 0)
                continue;
            var nameRegex = string.Join('|', patterns.Select(p => "(?:" + Wildcard(p) + ")"));
            if (flag == "REMOVESELF" && patterns is ["*"] or ["*.*"])
                actions.Add(new CleanerAction("delete", "walk.top", roots, NWholeRegex: excludes));
            else if (flag is "RECURSE" or "REMOVESELF")
                actions.Add(new CleanerAction("delete", "walk.files", roots, Regex: $"^(?:{nameRegex})$", NWholeRegex: excludes));
            else
                actions.Add(new CleanerAction("delete", "glob", roots.SelectMany(r => patterns.Select(p => Path.Combine(r, p))).ToList(), Type: "f", NWholeRegex: excludes));
        }
        if (!registryExcluded)
        {
            foreach (var regKey in entry.All("RegKey"))
            {
                var parts = regKey.Split('|');
                actions.Add(new CleanerAction("winreg", "file", [parts[0]], Name: parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null));
            }
        }
        if (actions.Count == 0)
            return null;

        var warning = entry.One("Warning");
        return new CleanerOption
        {
            Id = Slug(entry.Name),
            Label = entry.Name,
            Warning = warning,
            Actions = actions,
            // Topluluk tanımları: kullanıcı kendisi seçer.
            Risk = CleanerRisk.Caution,
            RequiresAdmin = actions.Any(a => a.Command == "delete" ? a.Paths.SelectMany(platform.Expander.Expand).Any(platform.RequiresAdmin) : a.Paths.Any(platform.RegistryRequiresAdmin)),
        };
    }

    /// <summary>ExcludeKey: FILE|klasör|desen, PATH|klasör ya da PATH|klasör|desen → tam yol için tek bir hariç tutma ifadesi.</summary>
    private static string? Excludes(Entry entry, ICleaningPlatform platform, out bool registryExcluded)
    {
        registryExcluded = false;
        var parts = new List<string>();
        foreach (var exclude in entry.All("ExcludeKey"))
        {
            var fields = exclude.Split('|');
            if (fields[0].Equals("REG", StringComparison.OrdinalIgnoreCase))
            {
                registryExcluded = true; // Kayıt defteri istisnası varsa o girişin kayıt kuralları hiç uygulanmaz.
                continue;
            }
            if (fields.Length < 2)
                continue;
            var pattern = fields.Length > 2 && fields[2].Length > 0
                ? "(?:" + string.Join('|', fields[2].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(Wildcard)) + ")"
                : null;
            foreach (var folder in Paths(fields[1].TrimEnd('\\'), platform))
            {
                var root = Regex.Escape(folder) + @"\\";
                parts.Add(fields[0].Equals("FILE", StringComparison.OrdinalIgnoreCase)
                    ? $"^{root}{pattern ?? ".*"}$"
                    : pattern is null ? $"^{root}" : $@"^{root}(?:.*\\)?{pattern}$");
            }
        }
        return parts.Count == 0 ? null : string.Join('|', parts);
    }

    /// <summary>Winapp2 değişkenlerini MOP'unkilere çevirir; %ProgramFiles% hem 64 hem 32 bitlik klasördür.</summary>
    internal static IReadOnlyList<string> Paths(string raw, ICleaningPlatform platform)
    {
        var text = raw.Replace("%LocalLowAppData%", "%LocalAppDataLow%", StringComparison.OrdinalIgnoreCase);
        var variants = new List<string> { text };
        foreach (var (variable, folders) in new[]
                 {
                     ("%ProgramFiles%", new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }),
                     ("%CommonProgramFiles%", new[] { Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86 }),
                 })
        {
            if (!text.Contains(variable, StringComparison.OrdinalIgnoreCase))
                continue;
            variants = folders.Select(Environment.GetFolderPath).Where(f => f.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .SelectMany(f => variants.Select(v => v.Replace(variable, f, StringComparison.OrdinalIgnoreCase))).ToList();
        }
        return variants.SelectMany(platform.Expander.Expand).Where(Path.IsPathFullyQualified).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string Wildcard(string pattern) =>
        Regex.Escape(pattern).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal);

    internal static string Slug(string name)
    {
        var builder = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            builder.Append(char.IsAsciiLetterOrDigit(c) ? c : '_');
        return MultiUnderscore().Replace(builder.ToString(), "_").Trim('_');
    }

    private static CleanerOption Clone(CleanerOption option, string id) => new()
    {
        Id = id,
        Label = option.Label,
        Warning = option.Warning,
        Actions = option.Actions,
        Risk = option.Risk,
        RequiresAdmin = option.RequiresAdmin,
    };

    [GeneratedRegex("_+")]
    private static partial Regex MultiUnderscore();
}
