using System.Text;

namespace Mop.Core.Cleaning;

/// <summary>
/// Temizleyici yollarındaki değişkenleri açar: %AD%, $AD, ${AD} ve ~.
/// Platform ek değişken verebilir (ör. Windows'ta CommonAppData, LocalAppDataLow);
/// bir değişkenin birden çok değeri olabilir (ProgramFiles → 64 ve 32 bit).
/// </summary>
public sealed class PathExpander(IReadOnlyDictionary<string, IReadOnlyList<string>> extraVariables, bool caseInsensitive)
{
    private readonly Dictionary<string, IReadOnlyList<string>> _extra =
        new(extraVariables, caseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    /// <summary>Yolu açar; çok değerli değişkenler birden fazla yol üretir.</summary>
    public IReadOnlyList<string> Expand(string path)
    {
        var results = new List<string>();
        Expand(path, 0, new StringBuilder(), results);
        return results
            .Select(Normalize)
            .Where(p => p.Length > 0)
            .Distinct(caseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToList();
    }

    private void Expand(string path, int index, StringBuilder current, List<string> results)
    {
        if (index == 0 && path.StartsWith('~'))
        {
            current.Append(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            index = 1;
        }

        while (index < path.Length)
        {
            var c = path[index];
            if ((c == '%' || c == '$') && TryReadVariable(path, index, out var name, out var end))
            {
                var values = Lookup(name);
                if (values.Count == 0)
                {
                    // Bilinmeyen değişken olduğu gibi kalır ($Recycle.Bin gibi gerçek adlar bozulmasın).
                    // Açılamayan bir yol göreli kalır ve PathGuard tarafından reddedilir.
                    current.Append(path, index, end - index);
                    index = end;
                    continue;
                }
                foreach (var value in values)
                {
                    var branch = new StringBuilder(current.ToString()).Append(value);
                    Expand(path, end, branch, results);
                }
                return;
            }
            current.Append(c);
            index++;
        }
        results.Add(current.ToString());
    }

    private static bool TryReadVariable(string path, int start, out string name, out int end)
    {
        name = "";
        end = start;
        if (path[start] == '%')
        {
            var close = path.IndexOf('%', start + 1);
            if (close <= start + 1)
                return false;
            name = path[(start + 1)..close];
            end = close + 1;
            return name.All(IsNameChar);
        }

        // $AD veya ${AD}; $$ad$$ okuyucuda açılmış olmalı.
        if (start + 1 >= path.Length)
            return false;
        if (path[start + 1] == '{')
        {
            var close = path.IndexOf('}', start + 2);
            if (close < 0)
                return false;
            name = path[(start + 2)..close];
            end = close + 1;
            return name.Length > 0 && name.All(IsNameChar);
        }
        var i = start + 1;
        while (i < path.Length && IsNameChar(path[i]))
            i++;
        if (i == start + 1)
            return false;
        name = path[(start + 1)..i];
        end = i;
        return true;
    }

    private static bool IsNameChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '(' or ')';

    private IReadOnlyList<string> Lookup(string name)
    {
        if (_extra.TryGetValue(name, out var values))
            return values;
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(value) ? [] : [value];
    }

    private static string Normalize(string path)
    {
        var separator = Path.DirectorySeparatorChar;
        var alt = separator == '\\' ? '/' : '\\';
        var normalized = path.Replace(alt, separator);
        // Ardışık ayırıcıları teke indir (UNC başlangıcı hariç).
        var prefix = normalized.StartsWith(new string(separator, 2), StringComparison.Ordinal) ? new string(separator, 2) : "";
        var body = normalized[prefix.Length..];
        while (body.Contains(new string(separator, 2), StringComparison.Ordinal))
            body = body.Replace(new string(separator, 2), separator.ToString(), StringComparison.Ordinal);
        var result = prefix + body;
        return result.Length > 3 ? result.TrimEnd(separator) : result;
    }
}
