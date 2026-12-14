using Mop.Core.DiskAnalysis;
using Mop.Tests.Cleaning;

namespace Mop.Tests.DiskAnalysis;

public class DiskScannerTests
{
    [Fact]
    public async Task Sizes_and_counts_add_up_through_the_tree()
    {
        using var box = new Sandbox();
        box.File(@"a\one.bin", 100);
        box.File(@"a\b\two.bin", 250);
        box.File(@"c\three.bin", 50);

        var root = await DiskScanner.ScanAsync(box.Root, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(400, root.Size);
        Assert.Equal(3, root.FileCount);
        var a = root.Directories.Single(d => d.Name == "a");
        Assert.Equal(350, a.Size);
        Assert.Equal(Path.Combine(box.Root, "a", "b"), a.Directories.Single().FullPath);
    }

    [Fact]
    public async Task Junctions_are_not_counted_twice()
    {
        using var box = new Sandbox();
        box.File(@"real\big.bin", 1000);
        box.Dir("links");
        box.Junction(Path.Combine(box.Root, @"links\again"), Path.Combine(box.Root, "real"));

        var root = await DiskScanner.ScanAsync(box.Root, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1000, root.Size);
    }

    [Fact]
    public async Task Queries_find_largest_files_extensions_and_empty_folders()
    {
        using var box = new Sandbox();
        box.File(@"x\movie.mkv", 5000);
        box.File(@"x\song.mp3", 300);
        box.File(@"y\other.mp3", 200);
        box.Dir(@"empty\nested\deeper");
        box.Dir(@"y\alsoempty");

        var root = await DiskScanner.ScanAsync(box.Root, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["movie.mkv", "song.mp3"], DiskQueries.LargestFiles(root, 2).Select(f => Path.GetFileName(f.Path)));
        var mp3 = DiskQueries.ByExtension(root).Single(e => e.Extension == ".mp3");
        Assert.Equal((500L, 2L), (mp3.Bytes, mp3.Count));
        Assert.Equal(
            [Path.Combine(box.Root, "empty"), Path.Combine(box.Root, @"y\alsoempty")],
            DiskQueries.EmptyFolders(root));
    }
}

public class DuplicateFinderTests
{
    [Fact]
    public async Task Identical_files_are_grouped_and_different_ones_are_not()
    {
        using var box = new Sandbox();
        var content = Enumerable.Range(0, 5000).Select(i => (byte)i).ToArray();
        File.WriteAllBytes(box.File("a.dat"), content);
        File.WriteAllBytes(box.File(@"sub\copy.dat"), content);
        var different = content.ToArray();
        different[2500] ^= 0xFF;
        File.WriteAllBytes(box.File("same-size-different.dat"), different);

        var groups = await DuplicateFinder.FindAsync(Files(box.Root), 1, cancellationToken: TestContext.Current.CancellationToken);

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Paths.Count);
        Assert.Equal(5000, group.Wasted);
    }

    [Fact]
    public async Task Large_files_that_differ_only_in_the_middle_are_not_duplicates()
    {
        using var box = new Sandbox();
        var content = new byte[200_000];
        new Random(1).NextBytes(content);
        File.WriteAllBytes(box.File("one.bin"), content);
        var middleChanged = content.ToArray();
        middleChanged[100_000] ^= 0xFF; // Baştaki ve sondaki 16 KB aynı.
        File.WriteAllBytes(box.File("two.bin"), middleChanged);
        File.WriteAllBytes(box.File("three.bin"), content);

        var groups = await DuplicateFinder.FindAsync(Files(box.Root), 1, cancellationToken: TestContext.Current.CancellationToken);

        var group = Assert.Single(groups);
        Assert.Equal(["one.bin", "three.bin"], group.Paths.Select(Path.GetFileName).Order());
    }

    private static IEnumerable<(string, long)> Files(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Select(p => (p, new FileInfo(p).Length));
}

public class TreemapLayoutTests
{
    [Fact]
    public void Rectangles_fill_the_bounds_in_proportion_to_weight()
    {
        double[] weights = [600, 300, 60, 30, 10];
        var bounds = new TreemapRect(0, 0, 400, 250);

        var rects = TreemapLayout.Layout(weights, bounds);

        Assert.Equal(bounds.Area, rects.Sum(r => r.Area), precision: 6);
        for (var i = 0; i < weights.Length; i++)
        {
            Assert.Equal(weights[i] / weights.Sum() * bounds.Area, rects[i].Area, precision: 6);
            Assert.InRange(rects[i].X, 0, 400);
            Assert.InRange(rects[i].Y, 0, 250);
            Assert.True(rects[i].X + rects[i].Width <= 400 + 1e-9);
            Assert.True(rects[i].Y + rects[i].Height <= 250 + 1e-9);
        }
    }

    [Fact]
    public void Rectangles_do_not_overlap()
    {
        var rects = TreemapLayout.Layout([5, 4, 3, 2, 1, 1, 1], new TreemapRect(0, 0, 300, 300));
        for (var i = 0; i < rects.Length; i++)
        {
            for (var j = i + 1; j < rects.Length; j++)
            {
                var overlapW = Math.Min(rects[i].X + rects[i].Width, rects[j].X + rects[j].Width) - Math.Max(rects[i].X, rects[j].X);
                var overlapH = Math.Min(rects[i].Y + rects[i].Height, rects[j].Y + rects[j].Height) - Math.Max(rects[i].Y, rects[j].Y);
                Assert.False(overlapW > 1e-6 && overlapH > 1e-6, $"{i} and {j} overlap");
            }
        }
    }

    [Fact]
    public void Squarified_keeps_boxes_close_to_square()
    {
        var rects = TreemapLayout.Layout(Enumerable.Repeat(1.0, 16).ToArray(), new TreemapRect(0, 0, 400, 400));
        Assert.All(rects, r => Assert.InRange(Math.Max(r.Width / r.Height, r.Height / r.Width), 1, 2));
    }
}

public class FileTypeGroupsTests
{
    [Fact]
    public void No_extension_belongs_to_two_groups()
    {
        var all = FileTypeGroups.All.SelectMany(g => g.Extensions).ToList();
        Assert.Equal(all.Count, all.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData("film.MKV", "video")]
    [InlineData("app.ts", "code")]
    [InlineData("noextension", "other")]
    public void Files_are_classified_by_extension(string name, string expected) =>
        Assert.Equal(expected, FileTypeGroups.Of(name));
}
