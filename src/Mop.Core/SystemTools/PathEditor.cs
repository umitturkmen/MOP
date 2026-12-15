namespace Mop.Core.SystemTools;

public enum PathScope
{
    User,
    System,
}

public sealed record PathEntry(string Value, string Expanded, bool Exists, bool IsDuplicate);

public interface IPathManager
{
    IReadOnlyList<PathEntry> Load(PathScope scope);

    /// <summary>Önce yedek alır, sonra PATH değerini günceller. System kapsamı yönetici yetkisi ister.</summary>
    Task<bool> SaveAsync(PathScope scope, IReadOnlyList<string> entries, CancellationToken cancellationToken = default);
}

/// <summary>Kullanıcı ve sistem PATH ortam değişkeni ayrıştırma, doğrulama ve düzenleme yardımcıları.</summary>
public static class PathEditor
{
    public static IReadOnlyList<PathEntry> Parse(
        string? rawPath,
        Func<string, string>? expandEnv = null,
        Func<string, bool>? directoryExists = null)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
            return [];

        expandEnv ??= Environment.ExpandEnvironmentVariables;
        directoryExists ??= Directory.Exists;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<PathEntry>();
        foreach (var part in rawPath.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Length == 0)
                continue;
            var expanded = expandEnv(part);
            var normalized = expanded.TrimEnd('\\', '/');
            var isDup = !seen.Add(normalized.Length == 0 ? expanded : normalized);
            var exists = !string.IsNullOrWhiteSpace(expanded) && directoryExists(expanded);
            result.Add(new PathEntry(part, expanded, exists, isDup));
        }
        return result;
    }

    public static bool IsValidEntry(string? entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return false;
        foreach (var ch in entry)
        {
            if (ch == ';' || char.IsControl(ch))
                return false;
        }
        return true;
    }

    public static string Format(IEnumerable<string> entries) =>
        string.Join(';', entries.Select(e => e.Trim()).Where(IsValidEntry));

    public static IReadOnlyList<string> Move(IReadOnlyList<string> items, int index, int delta)
    {
        var target = index + delta;
        if (index < 0 || index >= items.Count || target < 0 || target >= items.Count || index == target)
            return items;
        var copy = items.ToList();
        (copy[index], copy[target]) = (copy[target], copy[index]);
        return copy;
    }

    public static IReadOnlyList<string> RemoveMissing(IReadOnlyList<PathEntry> entries) =>
        entries.Where(e => e.Exists).Select(e => e.Value).ToList();

    public static IReadOnlyList<string> RemoveDuplicates(IReadOnlyList<PathEntry> entries) =>
        entries.Where(e => !e.IsDuplicate).Select(e => e.Value).ToList();
}
