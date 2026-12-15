using System.Xml.Linq;

namespace Mop.Core.Cleaning;

/// <summary>
/// BleachBit'in CleanerML biçimini okur (https://docs.bleachbit.org/cml/cleanerml.html).
/// MOP ek nitelikleri: cleaner/@category, option/@risk, option/@admin, action/@olderthan (gün).
/// </summary>
public static class CleanerMlReader
{
    /// <summary>Motorun çalıştırabildiği komutlar.</summary>
    public static readonly IReadOnlySet<string> SupportedCommands =
        new HashSet<string>(BrowserDatabases.Commands, StringComparer.Ordinal) { "delete", "winreg", "json", "ini", "mop.recyclebin", "mop.clipboard" };

    /// <summary>Atlanması veri kaybına ya da yanıltıcı sonuca yol açmayan komutlar (sadece optimizasyon).</summary>
    public static readonly IReadOnlySet<string> IgnorableCommands =
        new HashSet<string>(StringComparer.Ordinal) { "win.shell.change.notify" };

    /// <summary>Kullanıcı verisi sildiği için varsayılan seçili gelmeyen BleachBit seçenekleri.</summary>
    private static readonly HashSet<string> CautionOptionIds = new(StringComparer.Ordinal)
    {
        "history", "cookies", "session", "passwords", "site_data", "site_preferences", "form_history",
        "forms", "sync", "url_history", "search_engines", "downloads", "search_history", "chat_logs",
        "mru", "recent_documents", "run", "known_files", "known_clients", "backup", "file_history",
        "memory", "ai", "gradle_cache", "downloaded_podcasts", "index", "dom", "passwords_db",
    };

    /// <summary>
    /// XML'i okur. Bu işletim sisteminde geçerli olmayan temizleyici için null döner.
    /// Desteklenmeyen bir komut içeren seçenekler atlanır (yarım temizlik yanıltıcı olurdu).
    /// </summary>
    public static CleanerDefinition? Parse(string xml, string os)
    {
        var root = XDocument.Parse(xml).Root ?? throw new FormatException("Empty CleanerML document.");
        if (root.Name.LocalName != "cleaner")
            return null;
        if (!Matches((string?)root.Attribute("os"), os))
            return null;

        var id = Required(root, "id");
        var vars = ReadVars(root, os);

        var options = new List<CleanerOption>();
        foreach (var option in root.Elements("option"))
        {
            var parsed = ReadOption(option, vars, os);
            if (parsed is not null)
                options.Add(parsed);
        }
        if (options.Count == 0)
            return null;

        return new CleanerDefinition
        {
            Id = id,
            Label = root.Element("label")?.Value.Trim() ?? id,
            Description = root.Element("description")?.Value.Trim(),
            Category = Enum.TryParse<CleanerCategory>((string?)root.Attribute("category"), ignoreCase: true, out var category)
                ? category
                : CleanerCategory.Application,
            RunningProcesses = root.Elements("running")
                .Where(r => (string?)r.Attribute("type") == "exe" && Matches((string?)r.Attribute("os"), os))
                .Select(r => r.Value.Trim())
                .Where(r => r.Length > 0)
                .ToList(),
            Options = options,
        };
    }

    private static CleanerOption? ReadOption(XElement option, Dictionary<string, List<string>> vars, string os)
    {
        var id = Required(option, "id");
        var actions = new List<CleanerAction>();
        foreach (var action in option.Elements("action"))
        {
            if (!Matches((string?)action.Attribute("os"), os))
                continue;

            var command = Required(action, "command");
            if (IgnorableCommands.Contains(command))
                continue;
            if (!SupportedCommands.Contains(command))
                return null;

            var search = (string?)action.Attribute("search") ?? "file";
            if (search == "deep")
                continue; // DeepScan tüm diski tarar; ayrı bir özellik olarak ele alınacak.

            var rawPath = (string?)action.Attribute("path");
            actions.Add(new CleanerAction(
                command,
                search,
                rawPath is null ? [] : ExpandVars(rawPath, vars),
                Name: (string?)action.Attribute("name"),
                Regex: (string?)action.Attribute("regex"),
                NRegex: (string?)action.Attribute("nregex"),
                WholeRegex: (string?)action.Attribute("wholeregex"),
                NWholeRegex: (string?)action.Attribute("nwholeregex"),
                Type: (string?)action.Attribute("type"),
                OlderThanDays: int.TryParse((string?)action.Attribute("olderthan"), out var days) ? days : null,
                Address: (string?)action.Attribute("address"),
                Section: (string?)action.Attribute("section"),
                Parameter: (string?)action.Attribute("parameter")));
        }
        if (actions.Count == 0)
            return null;

        var warning = option.Element("warning")?.Value.Trim();
        var risk = (string?)option.Attribute("risk") switch
        {
            "caution" => CleanerRisk.Caution,
            "safe" => CleanerRisk.Safe,
            _ => warning is not null || CautionOptionIds.Contains(id) ? CleanerRisk.Caution : CleanerRisk.Safe,
        };

        return new CleanerOption
        {
            Id = id,
            Label = option.Element("label")?.Value.Trim() ?? id,
            Description = option.Element("description")?.Value.Trim(),
            Warning = warning,
            Actions = actions,
            Risk = risk,
            RequiresAdmin = (string?)option.Attribute("admin") == "true",
        };
    }

    private static Dictionary<string, List<string>> ReadVars(XElement root, string os)
    {
        var vars = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var v in root.Elements("var"))
        {
            var values = v.Elements("value")
                .Where(value => Matches((string?)value.Attribute("os"), os))
                .Select(value => value.Value.Trim())
                .ToList();
            if (values.Count > 0)
                vars[Required(v, "name")] = values;
        }
        return vars;
    }

    /// <summary>$$ad$$ yer tutucularını açar; çok değerli değişkenler tüm kombinasyonları üretir.</summary>
    internal static List<string> ExpandVars(string path, IReadOnlyDictionary<string, List<string>> vars)
    {
        var results = new List<string> { path };
        foreach (var (name, values) in vars)
        {
            var token = $"$${name}$$";
            if (!path.Contains(token, StringComparison.Ordinal))
                continue;
            results = results.SelectMany(r => values.Select(v => r.Replace(token, v, StringComparison.Ordinal))).ToList();
        }
        return results.Distinct(StringComparer.Ordinal).ToList();
    }

    private static bool Matches(string? osAttribute, string os) =>
        osAttribute is null || osAttribute == os
        || (osAttribute == "unix" && os is "linux" or "macos")
        || (osAttribute == "posix" && os is "linux" or "macos");

    private static string Required(XElement element, string attribute) =>
        (string?)element.Attribute(attribute)
        ?? throw new FormatException($"<{element.Name.LocalName}> is missing the '{attribute}' attribute.");
}
