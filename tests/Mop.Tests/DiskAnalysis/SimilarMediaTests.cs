using System.Text;
using Mop.Core.DiskAnalysis;
using Xunit;

namespace Mop.Tests.DiskAnalysis;

public sealed class SimilarMediaTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mop-similar-tests-" + Guid.NewGuid().ToString("N")[..8]);

    public SimilarMediaTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void PerceptualHash_groups_near_identical_gradients_and_separates_opposite_ones()
    {
        // Soldan sağa açılan gradient
        var gradA = new byte[72];
        var gradB = new byte[72];
        var inverted = new byte[72];
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 9; x++)
            {
                gradA[y * 9 + x] = (byte)(x * 28);
                gradB[y * 9 + x] = (byte)Math.Min(255, x * 28 + 3); // hafif parlaklık farkı
                inverted[y * 9 + x] = (byte)(255 - x * 28);         // ters gradient
            }
        }

        var hA = PerceptualHash.ComputeDHash(gradA);
        var hB = PerceptualHash.ComputeDHash(gradB);
        var hInv = PerceptualHash.ComputeDHash(inverted);

        Assert.Equal(0, PerceptualHash.HammingDistance(hA, hB));
        Assert.True(PerceptualHash.HammingDistance(hA, hInv) > 30);

        var groups = PerceptualHash.GroupSimilar([
            new HashedImage("a.jpg", 2000, hA),
            new HashedImage("b.jpg", 1000, hB),
            new HashedImage("c.jpg", 1500, hInv),
        ]);

        Assert.Single(groups);
        Assert.Equal(["a.jpg", "b.jpg"], groups[0].Paths);
    }

    [Fact]
    public void MusicIdentityKey_reads_ID3v1_tags_and_strips_track_numbers()
    {
        var mp3A = Path.Combine(_root, "01 - Track.mp3");
        var mp3B = Path.Combine(_root, "copy.mp3");
        var tag = new byte[128];
        Encoding.Latin1.GetBytes("TAG").CopyTo(tag, 0);
        Encoding.Latin1.GetBytes("Bohemian Rhapsody").CopyTo(tag, 3);
        Encoding.Latin1.GetBytes("Queen").CopyTo(tag, 33);
        File.WriteAllBytes(mp3A, tag);
        File.WriteAllBytes(mp3B, tag);

        Assert.Equal("Queen - Bohemian Rhapsody", SimilarMediaFinder.MusicIdentityKey(mp3A));
        Assert.Equal(SimilarMediaFinder.MusicIdentityKey(mp3A), SimilarMediaFinder.MusicIdentityKey(mp3B));

        Assert.Equal("my song", SimilarMediaFinder.MusicIdentityKey(@"C:\music\03 - My_Song.flac"));
    }

    [Fact]
    public void ParseCzkawkaJson_reads_groups()
    {
        const string json = """
            [
              [
                {"path": "C:\\Videos\\a.mp4", "size": 1024},
                {"path": "C:\\Videos\\a_copy.mp4", "size": 900}
              ]
            ]
            """;
        var groups = SimilarMediaFinder.ParseCzkawkaJson(json);
        Assert.Single(groups);
        Assert.Equal(2, groups[0].Paths.Count);
        Assert.Equal(@"C:\Videos\a.mp4", groups[0].Paths[0]);
    }
}
