using System.Text.Json;

namespace Mop.Core.Programs;

/// <summary>Scoop, Chocolatey, pip ve npm komut satırı çıktılarının saf ayrıştırıcıları.</summary>
public static class PackageManagerParsers
{
    public static IReadOnlyList<InstalledApp> ParseScoopList(string output)
    {
        var list = new List<InstalledApp>();
        var inTable = false;
        foreach (var raw in output.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = raw.Trim();
            if (line.Length == 0)
                continue;
            if (line.StartsWith("----", StringComparison.Ordinal))
            {
                inTable = true;
                continue;
            }
            if (!inTable)
                continue;

            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                continue;
            var name = parts[0];
            var version = parts[1];
            var bucket = parts.Length >= 3 ? parts[2] : null;
            list.Add(new InstalledApp(
                Id: $"scoop:{name}",
                Name: name,
                Source: AppSource.Scoop,
                Publisher: bucket,
                Version: version));
        }
        return list;
    }

    public static IReadOnlyList<AppUpdate> ParseScoopStatus(string output)
    {
        var list = new List<AppUpdate>();
        var inTable = false;
        foreach (var raw in output.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var line = raw.Trim();
            if (line.Length == 0)
                continue;
            if (line.StartsWith("----", StringComparison.Ordinal))
            {
                inTable = true;
                continue;
            }
            if (!inTable)
                continue;

            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
                continue;
            var name = parts[0];
            var current = parts[1];
            var latest = parts[2];
            if (string.Equals(current, latest, StringComparison.OrdinalIgnoreCase))
                continue;
            list.Add(new AppUpdate(name, name, current, latest, "scoop"));
        }
        return list;
    }

    /// <summary>choco list --limit-output: her satır "ad|sürüm".</summary>
    public static IReadOnlyList<InstalledApp> ParseChocoList(string output)
    {
        var list = new List<InstalledApp>();
        foreach (var raw in output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = raw.IndexOf('|');
            if (idx <= 0 || idx == raw.Length - 1)
                continue;
            var name = raw[..idx].Trim();
            var version = raw[(idx + 1)..].Trim();
            if (name.Length == 0 || version.Length == 0)
                continue;
            list.Add(new InstalledApp(
                Id: $"choco:{name}",
                Name: name,
                Source: AppSource.Chocolatey,
                Version: version,
                RequiresAdmin: true));
        }
        return list;
    }

    /// <summary>choco outdated --limit-output: her satır "ad|mevcut|yeni|sabit".</summary>
    public static IReadOnlyList<AppUpdate> ParseChocoOutdated(string output)
    {
        var list = new List<AppUpdate>();
        foreach (var raw in output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = raw.Split('|');
            if (parts.Length < 3)
                continue;
            var name = parts[0].Trim();
            var current = parts[1].Trim();
            var available = parts[2].Trim();
            if (name.Length == 0 || current.Length == 0 || available.Length == 0)
                continue;
            if (string.Equals(current, available, StringComparison.OrdinalIgnoreCase))
                continue;
            list.Add(new AppUpdate(name, name, current, available, "choco"));
        }
        return list;
    }

    /// <summary>pip list --format=json</summary>
    public static IReadOnlyList<InstalledApp> ParsePipList(string json)
    {
        var list = new List<InstalledApp>();
        if (string.IsNullOrWhiteSpace(json))
            return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return list;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.TryGetProperty("name", out var n) ? n.GetString() : null;
                var version = item.TryGetProperty("version", out var v) ? v.GetString() : null;
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                list.Add(new InstalledApp(
                    Id: $"pip:{name}",
                    Name: name,
                    Source: AppSource.Pip,
                    Version: version));
            }
        }
        catch (JsonException)
        {
            // Bozuk çıktı varsa sessizce boş dön.
        }
        return list;
    }

    /// <summary>pip list --outdated --format=json</summary>
    public static IReadOnlyList<AppUpdate> ParsePipOutdated(string json)
    {
        var list = new List<AppUpdate>();
        if (string.IsNullOrWhiteSpace(json))
            return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return list;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var name = item.TryGetProperty("name", out var n) ? n.GetString() : null;
                var version = item.TryGetProperty("version", out var v) ? v.GetString() : null;
                var latest = item.TryGetProperty("latest_version", out var l) ? l.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(latest))
                    continue;
                list.Add(new AppUpdate(name, name, version, latest, "pip"));
            }
        }
        catch (JsonException)
        {
        }
        return list;
    }

    /// <summary>npm list -g --depth=0 --json</summary>
    public static IReadOnlyList<InstalledApp> ParseNpmGlobalList(string json)
    {
        var list = new List<InstalledApp>();
        if (string.IsNullOrWhiteSpace(json))
            return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("dependencies", out var deps) || deps.ValueKind != JsonValueKind.Object)
                return list;
            foreach (var prop in deps.EnumerateObject())
            {
                var version = prop.Value.TryGetProperty("version", out var v) ? v.GetString() : null;
                list.Add(new InstalledApp(
                    Id: $"npm:{prop.Name}",
                    Name: prop.Name,
                    Source: AppSource.Npm,
                    Version: version));
            }
        }
        catch (JsonException)
        {
        }
        return list;
    }

    /// <summary>npm outdated -g --json</summary>
    public static IReadOnlyList<AppUpdate> ParseNpmGlobalOutdated(string json)
    {
        var list = new List<AppUpdate>();
        if (string.IsNullOrWhiteSpace(json))
            return list;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return list;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                var current = prop.Value.TryGetProperty("current", out var c) ? c.GetString() : null;
                var latest = prop.Value.TryGetProperty("latest", out var l) ? l.GetString() : null;
                if (string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(latest))
                    continue;
                if (string.Equals(current, latest, StringComparison.OrdinalIgnoreCase))
                    continue;
                list.Add(new AppUpdate(prop.Name, prop.Name, current, latest, "npm"));
            }
        }
        catch (JsonException)
        {
        }
        return list;
    }
}
