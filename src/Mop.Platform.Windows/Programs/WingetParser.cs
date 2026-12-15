using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>
/// "winget upgrade" tablosunu okur. Başlıklar Windows diline göre değiştiği için sütunlar
/// metinden değil, başlığın altındaki çizgi satırına göre konumdan bulunur (UniGetUI'nin yöntemi).
/// </summary>
public static class WingetParser
{
    public static IReadOnlyList<AppUpdate> ParseUpgrades(string output)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var dashes = Array.FindIndex(lines, l => l.Trim().Length > 10 && l.Trim().All(c => c == '-'));
        if (dashes <= 0)
            return [];

        var header = lines[dashes - 1];
        var starts = ColumnStarts(header);
        if (starts.Count < 4)
            return [];

        var result = new List<AppUpdate>();
        foreach (var line in lines.Skip(dashes + 1))
        {
            if (line.Length <= starts[3])
                break; // Tablo bitti (ör. "3 yükseltme var.").
            var name = Cell(line, starts, 0);
            var id = Cell(line, starts, 1);
            var version = Cell(line, starts, 2);
            var available = Cell(line, starts, 3);
            if (id.Length == 0 || id.Contains(' ') || id.Contains('…') || available.Length == 0)
                continue;
            result.Add(new AppUpdate(name, id, version, available));
        }
        return result;
    }

    /// <summary>"winget list" tablosundaki kimlikler (ikinci sütun).</summary>
    public static IReadOnlySet<string> ParseIds(string output)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var dashes = Array.FindIndex(lines, l => l.Trim().Length > 10 && l.Trim().All(c => c == '-'));
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (dashes <= 0)
            return ids;
        var starts = ColumnStarts(lines[dashes - 1]);
        if (starts.Count < 3)
            return ids;
        foreach (var line in lines.Skip(dashes + 1))
        {
            var id = Cell(line, starts, 1);
            if (id.Length > 0 && !id.Contains(' ') && !id.Contains('…'))
                ids.Add(id);
        }
        return ids;
    }

    /// <summary>"winget search" tablosundaki ad, kimlik ve sürüm sütunlarını ayrıştırır.</summary>
    public static IReadOnlyList<WingetSearchResult> ParseSearch(string output)
    {
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var dashes = Array.FindIndex(lines, l => l.Trim().Length > 10 && l.Trim().All(c => c == '-'));
        if (dashes <= 0)
            return [];

        var starts = ColumnStarts(lines[dashes - 1]);
        if (starts.Count < 3)
            return [];

        var results = new List<WingetSearchResult>();
        foreach (var line in lines.Skip(dashes + 1))
        {
            var name = Cell(line, starts, 0);
            var id = Cell(line, starts, 1);
            var version = Cell(line, starts, 2);
            if (name.Length == 0 || id.Length == 0 || id.Contains(' ') || id.Contains('…'))
                continue;
            results.Add(new WingetSearchResult(name, id, version));
        }
        return results;
    }

    private static List<int> ColumnStarts(string header)
    {
        var starts = new List<int>();
        for (var i = 0; i < header.Length; i++)
        {
            if (header[i] != ' ' && (i == 0 || header[i - 1] == ' '))
                starts.Add(i);
        }
        return starts;
    }

    private static string Cell(string line, List<int> starts, int column)
    {
        var start = starts[column];
        var end = column + 1 < starts.Count ? starts[column + 1] : line.Length;
        if (start >= line.Length)
            return "";
        return line[start..Math.Min(end, line.Length)].Trim();
    }
}
