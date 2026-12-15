using System.Text.RegularExpressions;

namespace Mop.Core.DiskAnalysis;

/// <param name="Pattern">Ad: "*.mp4" gibi joker ya da (Regex ise) düzenli ifade; boşsa hepsi.</param>
/// <param name="Group">FileTypeGroups anahtarı (ör. "video"); boşsa tüm türler.</param>
public sealed record SearchQuery(string? Pattern, bool Regex = false, long MinBytes = 0, long MaxBytes = long.MaxValue, string? Group = null);

/// <summary>Taranmış ağaçta ada, boyuta ve türe göre arama (WinDirStat'ın bul/filtre özelliği).</summary>
public static class DiskSearch
{
    /// <exception cref="ArgumentException">Düzenli ifade geçersiz.</exception>
    public static IReadOnlyList<LargeFile> Find(DiskNode root, SearchQuery query, int limit = 2000)
    {
        var matcher = Matcher(query);
        var result = new List<LargeFile>();
        foreach (var node in DiskQueries.Walk(root))
        {
            foreach (var file in node.Files)
            {
                if (file.Size < query.MinBytes || file.Size > query.MaxBytes)
                    continue;
                if (query.Group is { Length: > 0 } group && FileTypeGroups.Of(file.Name) != group)
                    continue;
                if (matcher is not null && !matcher.IsMatch(file.Name))
                    continue;
                result.Add(new LargeFile(Path.Combine(node.FullPath, file.Name), file.Size));
            }
        }
        return result.OrderByDescending(f => f.Size).Take(limit).ToList();
    }

    private static Regex? Matcher(SearchQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Pattern))
            return null;
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        if (query.Regex)
            return new Regex(query.Pattern, options, TimeSpan.FromMilliseconds(200));
        var pattern = query.Pattern.Trim();
        // Joker yoksa adın içinde geçen metin aranır.
        if (!pattern.Contains('*') && !pattern.Contains('?'))
            pattern = $"*{pattern}*";
        return new Regex("^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace(@"\*", ".*", StringComparison.Ordinal).Replace(@"\?", ".", StringComparison.Ordinal) + "$", options);
    }
}
