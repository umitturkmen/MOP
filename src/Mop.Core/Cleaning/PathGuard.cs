namespace Mop.Core.Cleaning;

/// <summary>
/// Son güvenlik kapısı: temizleyici tanımı ne derse desin, buradaki yerlere dokunulmaz.
/// </summary>
public sealed class PathGuard
{
    private readonly StringComparison _comparison;
    private readonly HashSet<string> _exact;
    private readonly List<string> _trees;
    private volatile string[] _userExclusions = [];

    /// <summary>Kullanıcının "bu klasörlere dokunma" listesi; ayarlar değişince güncellenir.</summary>
    public void SetUserExclusions(IEnumerable<string> folders) =>
        _userExclusions = folders.Where(f => f.Length > 0).Select(Trim).ToArray();

    /// <summary>Çerezleri silinmeyen siteler (alt alan adları dahil); oturumlar açık kalır.</summary>
    public IReadOnlyList<string> KeepCookies { get; private set; } = [];

    public void SetKeepCookies(IEnumerable<string> domains) =>
        KeepCookies = domains.Select(d => d.Trim()).Where(d => d.Length > 0).ToArray();

    /// <param name="protectedExact">Kendisi silinemeyen klasörler (içindekiler silinebilir), ör. C:\Windows\Temp.</param>
    /// <param name="protectedTrees">Kendisi de içindeki hiçbir şey de silinemeyen klasörler, ör. Belgeler.</param>
    public PathGuard(IEnumerable<string> protectedExact, IEnumerable<string> protectedTrees, bool caseInsensitive)
    {
        _comparison = caseInsensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var comparer = caseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _exact = new HashSet<string>(protectedExact.Where(p => p.Length > 0).Select(Trim), comparer);
        _trees = protectedTrees.Where(p => p.Length > 0).Select(Trim).Distinct(comparer).ToList();
    }

    public bool CanDelete(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            return false;

        string full;
        try
        {
            full = Trim(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        // ".." ile başka yere kaçan yollar reddedilir.
        if (!string.Equals(full, Trim(path), _comparison))
            return false;

        // Kök ve kökün hemen altındaki klasörler (C:\, C:\Windows, C:\Users) asla silinmez.
        var root = Path.GetPathRoot(full) ?? "";
        var depth = full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length;
        if (depth < 2)
            return false;

        if (_exact.Contains(full))
            return false;

        foreach (var tree in _trees.Concat(_userExclusions))
        {
            if (string.Equals(full, tree, _comparison)
                || full.StartsWith(tree + Path.DirectorySeparatorChar, _comparison))
                return false;
        }
        return true;
    }

    private static string Trim(string path) => path.Length > 3 ? path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : path;
}
