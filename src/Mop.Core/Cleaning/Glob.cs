using System.Text;
using System.Text.RegularExpressions;

namespace Mop.Core.Cleaning;

/// <summary>
/// Python glob benzeri desen açılımı: *, ? ve [...] her yol parçasında kullanılabilir.
/// Desenin ortasındaki bağlantılar (junction/symlink) takip edilmez.
/// </summary>
public static class Glob
{
    public static bool HasMagic(string pattern) => pattern.AsSpan().IndexOfAny('*', '?', '[') >= 0;

    public static IEnumerable<string> Expand(string pattern, bool caseInsensitive)
    {
        if (!HasMagic(pattern))
        {
            if (File.Exists(pattern) || Directory.Exists(pattern))
                yield return pattern;
            yield break;
        }

        var root = Path.GetPathRoot(pattern);
        if (string.IsNullOrEmpty(root))
            yield break; // Göreli desenlere hiç dokunulmaz.

        var segments = pattern[root.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<string> current = [root];

        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var isLast = i == segments.Length - 1;
            current = HasMagic(segment)
                ? current.SelectMany(dir => Match(dir, segment, isLast, caseInsensitive)).ToList()
                : current.Select(dir => Path.Combine(dir, segment))
                    .Where(p => isLast ? File.Exists(p) || Directory.Exists(p) : Directory.Exists(p))
                    .ToList();
        }

        foreach (var path in current)
            yield return path;
    }

    private static IEnumerable<string> Match(string directory, string segment, bool isLast, bool caseInsensitive)
    {
        var regex = new Regex(ToRegex(segment), caseInsensitive ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant : RegexOptions.CultureInvariant);
        List<string> matches = [];
        try
        {
            foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos("*", Enumeration))
            {
                if (!isLast && (entry is not DirectoryInfo || entry.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                    continue;
                if (regex.IsMatch(entry.Name))
                    matches.Add(entry.FullName);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Erişilemeyen klasör: eşleşme yok sayılır.
        }
        return matches;
    }

    internal static readonly EnumerationOptions Enumeration = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
        MatchType = MatchType.Simple,
    };

    /// <summary>Tek bir yol parçasındaki glob desenini tam eşleşen bir regex'e çevirir.</summary>
    internal static string ToRegex(string segment)
    {
        var sb = new StringBuilder("^");
        for (var i = 0; i < segment.Length; i++)
        {
            var c = segment[i];
            switch (c)
            {
                case '*':
                    sb.Append(".*");
                    break;
                case '?':
                    sb.Append('.');
                    break;
                case '[':
                    var close = segment.IndexOf(']', i + 1);
                    if (close < 0)
                    {
                        sb.Append(@"\[");
                        break;
                    }
                    var body = segment[(i + 1)..close];
                    if (body.StartsWith('!'))
                        body = "^" + body[1..];
                    sb.Append('[').Append(body.Replace(@"\", @"\\", StringComparison.Ordinal)).Append(']');
                    i = close;
                    break;
                default:
                    sb.Append(Regex.Escape(c.ToString()));
                    break;
            }
        }
        return sb.Append('$').ToString();
    }

    /// <summary>Desenin joker karakterden önceki sabit kısmı (kurulu mu kontrolü için).</summary>
    public static string FixedPrefix(string pattern)
    {
        if (!HasMagic(pattern))
            return pattern;
        var magicAt = pattern.AsSpan().IndexOfAny('*', '?', '[');
        var lastSeparator = pattern.LastIndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], magicAt);
        return lastSeparator <= 0 ? "" : pattern[..lastSeparator];
    }
}
