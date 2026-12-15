namespace Mop.Core.DiskAnalysis;

public sealed record LargeFile(string Path, long Size);

public sealed record ExtensionStat(string Extension, long Bytes, long Count);

/// <summary>Taranmış ağaç üzerinde hızlı sorgular.</summary>
public static class DiskQueries
{
    /// <summary>En büyük n dosya (küçük bir yığınla, tüm listeyi sıralamadan).</summary>
    public static IReadOnlyList<LargeFile> LargestFiles(DiskNode root, int count)
    {
        var heap = new PriorityQueue<(DiskNode Node, DiskFile File), long>();
        foreach (var node in Walk(root))
        {
            foreach (var file in node.Files)
            {
                if (heap.Count < count)
                    heap.Enqueue((node, file), file.Size);
                else if (file.Size > heap.Peek().File.Size)
                    heap.EnqueueDequeue((node, file), file.Size);
            }
        }
        var result = new List<LargeFile>(heap.Count);
        while (heap.TryDequeue(out var item, out _))
            result.Add(new LargeFile(Path.Combine(item.Node.FullPath, item.File.Name), item.File.Size));
        result.Reverse();
        return result;
    }

    /// <summary>Uzantıya göre toplam boyut, büyükten küçüğe.</summary>
    public static IReadOnlyList<ExtensionStat> ByExtension(DiskNode root)
    {
        var stats = new Dictionary<string, (long Bytes, long Count)>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in Walk(root))
        {
            foreach (var file in node.Files)
            {
                var extension = Path.GetExtension(file.Name);
                stats.TryGetValue(extension, out var current);
                stats[extension] = (current.Bytes + file.Size, current.Count + 1);
            }
        }
        return stats.Select(kv => new ExtensionStat(kv.Key, kv.Value.Bytes, kv.Value.Count))
            .OrderByDescending(s => s.Bytes)
            .ToList();
    }

    /// <summary>İçinde hiç dosya olmayan en üst klasörler (iç içe boş klasörler tek satır görünür).</summary>
    public static IReadOnlyList<string> EmptyFolders(DiskNode root)
    {
        var result = new List<string>();
        var pending = new Stack<DiskNode>(root.Directories);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node.FileCount == 0 && !node.AccessDenied && !ContainsDenied(node))
            {
                result.Add(node.FullPath);
                continue;
            }
            foreach (var child in node.Directories)
                pending.Push(child);
        }
        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    /// <summary>0 baytlık dosyalar (czkawka). Bazıları programların işaret dosyasıdır; dikkatli silinmeli.</summary>
    public static IReadOnlyList<string> EmptyFiles(DiskNode root) =>
        Walk(root).SelectMany(node => node.Files.Where(f => f.Size == 0).Select(f => Path.Combine(node.FullPath, f.Name)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Kopya aramasına girecek tüm dosyalar.</summary>
    public static IEnumerable<(string Path, long Size)> AllFiles(DiskNode root) =>
        Walk(root).SelectMany(node => node.Files.Select(f => (Path.Combine(node.FullPath, f.Name), f.Size)));

    public static IEnumerable<DiskNode> Walk(DiskNode root)
    {
        var pending = new Stack<DiskNode>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            yield return node;
            foreach (var child in node.Directories)
                pending.Push(child);
        }
    }

    private static bool ContainsDenied(DiskNode node) => Walk(node).Any(n => n.AccessDenied);
}
