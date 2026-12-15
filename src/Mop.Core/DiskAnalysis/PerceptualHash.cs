using System.Numerics;

namespace Mop.Core.DiskAnalysis;

public sealed record HashedImage(string Path, long Size, ulong Hash);

public sealed record SimilarMediaGroup(string Label, IReadOnlyList<string> Paths);

/// <summary>
/// 64-bit algısal fark özeti (dHash): 9x8 gri tonlamalı piksel ızgarasından üretilir.
/// Küçük boyut değişikliği, yeniden sıkıştırma veya hafif renk farklarına dayanıklıdır.
/// </summary>
public static class PerceptualHash
{
    public const int GridWidth = 9;
    public const int GridHeight = 8;

    /// <summary>9x8 (72 bayt) gri tonlamalı ızgaradan 64-bit dHash hesaplar.</summary>
    public static ulong ComputeDHash(ReadOnlySpan<byte> grayscale9x8)
    {
        if (grayscale9x8.Length < GridWidth * GridHeight)
            throw new ArgumentException("Expected at least 72 bytes (9x8 grayscale).", nameof(grayscale9x8));

        ulong hash = 0;
        var bit = 0;
        for (var y = 0; y < GridHeight; y++)
        {
            var row = y * GridWidth;
            for (var x = 0; x < GridHeight; x++)
            {
                if (grayscale9x8[row + x] > grayscale9x8[row + x + 1])
                    hash |= 1UL << bit;
                bit++;
            }
        }
        return hash;
    }

    public static int HammingDistance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);

    /// <summary>Hamming mesafesi <= maxDistance olan resimleri gruplar (büyük dosya ilk sırada).</summary>
    public static IReadOnlyList<SimilarMediaGroup> GroupSimilar(IReadOnlyList<HashedImage> images, int maxDistance = 8)
    {
        if (images.Count < 2)
            return [];

        var parent = new int[images.Count];
        for (var i = 0; i < parent.Length; i++)
            parent[i] = i;

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        void Union(int a, int b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (ra != rb)
                parent[rb] = ra;
        }

        for (var i = 0; i < images.Count; i++)
        {
            var h = images[i].Hash;
            for (var j = i + 1; j < images.Count; j++)
            {
                if (HammingDistance(h, images[j].Hash) <= maxDistance)
                    Union(i, j);
            }
        }

        var buckets = new Dictionary<int, List<HashedImage>>();
        for (var i = 0; i < images.Count; i++)
        {
            var root = Find(i);
            if (!buckets.TryGetValue(root, out var list))
            {
                list = [];
                buckets[root] = list;
            }
            list.Add(images[i]);
        }

        return buckets.Values
            .Where(g => g.Count >= 2)
            .OrderByDescending(g => g.Count)
            .ThenByDescending(g => g.Sum(x => x.Size))
            .Select(g =>
            {
                var ordered = g.OrderByDescending(x => x.Size).Select(x => x.Path).ToList();
                return new SimilarMediaGroup(Path.GetFileName(ordered[0]), ordered);
            })
            .ToList();
    }
}
