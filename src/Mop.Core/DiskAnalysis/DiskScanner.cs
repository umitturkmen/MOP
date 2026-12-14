using System.IO.Enumeration;

namespace Mop.Core.DiskAnalysis;

public readonly record struct ScanProgress(long Files, long Bytes, string? CurrentFolder);

/// <summary>
/// Klasör ağacını paralel tarar (WinDirStat/czkawka yaklaşımı). Bağlantılara (junction/symlink)
/// girilmez; aynı veri iki kez sayılmaz ve döngüye girilmez.
/// </summary>
public static class DiskScanner
{
    // Üst seviyelerde paralel, derinde sıralı: çok sayıda küçük klasörde iş parçacığı yükü olmasın.
    private const int ParallelDepth = 3;

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    public static async Task<DiskNode> ScanAsync(string root, IProgress<ScanProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var node = new DiskNode(root.TrimEnd(Path.DirectorySeparatorChar) is { Length: > 2 } trimmed ? trimmed : root, parent: null);
        var counters = new Counters();

        using var timer = progress is null ? null : new Timer(_ =>
            progress.Report(new ScanProgress(Interlocked.Read(ref counters.Files), Interlocked.Read(ref counters.Bytes), counters.Current)),
            null, 200, 200);

        await Task.Run(() => ScanDirectory(node, root, 0, counters, cancellationToken), cancellationToken);
        node.Aggregate();
        progress?.Report(new ScanProgress(node.FileCount, node.Size, null));
        return node;
    }

    private static void ScanDirectory(DiskNode node, string path, int depth, Counters counters, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        counters.Current = path;

        var files = new List<DiskFile>();
        var subdirectories = new List<(DiskNode Node, string Path)>();
        try
        {
            var entries = new FileSystemEnumerable<(string Name, long Length, bool IsDirectory, bool IsLink)>(
                path,
                (ref FileSystemEntry e) => (e.FileName.ToString(), e.Length, e.IsDirectory, (e.Attributes & FileAttributes.ReparsePoint) != 0),
                Options);
            foreach (var entry in entries)
            {
                if (entry.IsLink)
                    continue; // Junction/symlink: hedefi başka yerde sayılır.
                if (entry.IsDirectory)
                {
                    var child = new DiskNode(entry.Name, node);
                    subdirectories.Add((child, Path.Combine(path, entry.Name)));
                }
                else
                {
                    files.Add(new DiskFile(entry.Name, entry.Length));
                    Interlocked.Increment(ref counters.Files);
                    Interlocked.Add(ref counters.Bytes, entry.Length);
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            node.AccessDenied = true;
        }

        node.Files = [.. files];
        foreach (var (child, _) in subdirectories)
            node.Directories.Add(child);

        if (depth < ParallelDepth && subdirectories.Count > 1)
        {
            Parallel.ForEach(subdirectories, new ParallelOptions { CancellationToken = ct },
                sub => ScanDirectory(sub.Node, sub.Path, depth + 1, counters, ct));
        }
        else
        {
            foreach (var (child, childPath) in subdirectories)
                ScanDirectory(child, childPath, depth + 1, counters, ct);
        }
    }

    private sealed class Counters
    {
        public long Files;
        public long Bytes;
        public volatile string? Current;
    }
}
