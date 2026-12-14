using System.IO.Hashing;

namespace Mop.Core.DiskAnalysis;

public sealed record DuplicateGroup(long Size, IReadOnlyList<string> Paths)
{
    /// <summary>Bir kopya dışındakiler silinirse açılacak yer.</summary>
    public long Wasted => Size * (Paths.Count - 1);
}

/// <summary>
/// czkawka'nın üç aşamalı yöntemi: aynı boyut → baş ve sondaki 16 KB'ın hash'i → tam hash (XxHash128).
/// Her aşama bir öncekinin elediği dosyaları hiç okumaz.
/// </summary>
public static class DuplicateFinder
{
    private const int PartialBytes = 16 * 1024;

    public static async Task<IReadOnlyList<DuplicateGroup>> FindAsync(
        IEnumerable<(string Path, long Size)> files,
        long minimumSize,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sameSize = files
            .Where(f => f.Size >= Math.Max(1, minimumSize))
            .GroupBy(f => f.Size)
            .Where(g => g.Count() > 1)
            .ToList();

        var total = sameSize.Sum(g => g.Count());
        var done = 0;
        var groups = new List<DuplicateGroup>();

        foreach (var group in sameSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var size = group.Key;
            var candidates = group.Select(f => f.Path).ToList();

            // Küçük dosyalarda kısmi hash tam hash'tir; ikinci okumaya gerek yok.
            var partial = await HashGroupsAsync(candidates, path => HashAsync(path, size <= PartialBytes * 2 ? null : PartialBytes, cancellationToken));
            foreach (var partialGroup in partial)
            {
                if (size <= PartialBytes * 2)
                {
                    groups.Add(new DuplicateGroup(size, partialGroup));
                    continue;
                }
                var full = await HashGroupsAsync(partialGroup, path => HashAsync(path, null, cancellationToken));
                groups.AddRange(full.Select(paths => new DuplicateGroup(size, paths)));
            }

            done += group.Count();
            progress?.Report(total == 0 ? 1 : (double)done / total);
        }

        return groups.OrderByDescending(g => g.Wasted).ToList();
    }

    private static async Task<List<List<string>>> HashGroupsAsync(IEnumerable<string> paths, Func<string, Task<UInt128?>> hash)
    {
        var byHash = new Dictionary<UInt128, List<string>>();
        foreach (var path in paths)
        {
            if (await hash(path) is not { } value)
                continue; // Okunamayan dosya kopya sayılmaz.
            if (!byHash.TryGetValue(value, out var list))
                byHash[value] = list = [];
            list.Add(path);
        }
        return byHash.Values.Where(l => l.Count > 1).ToList();
    }

    /// <param name="edgeBytes">Doluysa sadece baştan ve sondan bu kadar bayt okunur.</param>
    private static async Task<UInt128?> HashAsync(string path, int? edgeBytes, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 1 << 16, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var hasher = new XxHash128();
            var buffer = new byte[1 << 16];
            if (edgeBytes is { } edge)
            {
                await ReadIntoAsync(stream, hasher, buffer, edge, cancellationToken);
                stream.Seek(-edge, SeekOrigin.End);
                await ReadIntoAsync(stream, hasher, buffer, edge, cancellationToken);
            }
            else
            {
                await ReadIntoAsync(stream, hasher, buffer, long.MaxValue, cancellationToken);
            }
            return hasher.GetCurrentHashAsUInt128();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static async Task ReadIntoAsync(Stream stream, XxHash128 hasher, byte[] buffer, long limit, CancellationToken cancellationToken)
    {
        var remaining = limit;
        int read;
        while (remaining > 0 && (read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), cancellationToken)) > 0)
        {
            hasher.Append(buffer.AsSpan(0, read));
            remaining -= read;
        }
    }
}
