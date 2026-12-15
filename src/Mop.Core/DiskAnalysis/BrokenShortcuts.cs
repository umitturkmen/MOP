namespace Mop.Core.DiskAnalysis;

public sealed record BrokenShortcut(string Path, string Target);

/// <summary>Hedefi silinmiş kısayollar (czkawka'nın kırık bağlantılar özelliği).</summary>
public static class BrokenShortcuts
{
    public static IReadOnlyList<BrokenShortcut> Find(IEnumerable<string> shortcutFiles)
    {
        var result = new List<BrokenShortcut>();
        foreach (var file in shortcutFiles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (ShellLink.ReadTarget(File.ReadAllBytes(file)) is { } target && IsBroken(target))
                    result.Add(new BrokenShortcut(file, target));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Okunamayan kısayol kırık sayılmaz.
            }
        }
        return result;
    }

    /// <summary>Takılı olmayan sürücü ya da ağ yolu kırık sayılmaz; sadece var olan bir yerel diskte bulunmayan hedef.</summary>
    internal static bool IsBroken(string target)
    {
        if (!Path.IsPathFullyQualified(target) || target.StartsWith(@"\\", StringComparison.Ordinal))
            return false;
        var root = Path.GetPathRoot(target);
        if (root is null || !new DriveInfo(root).IsReady)
            return false;
        return !File.Exists(target) && !Directory.Exists(target);
    }

    /// <summary>Bir klasördeki kısayollar (alt klasörler dahil; bağlantılara girilmez).</summary>
    public static IEnumerable<string> ShortcutsIn(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
            : [];
}
