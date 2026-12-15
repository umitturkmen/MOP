using Mop.Platform.Windows;
using Mop.Tests.Cleaning;

namespace Mop.Tests.DiskAnalysis;

public sealed class HardLinkAndCompressionTests
{
    [Fact]
    public void DuplicateBecomesAHardLinkToTheKeptFile()
    {
        using var box = new Sandbox();
        var keep = box.File(@"a\photo.jpg", 4096);
        var duplicate = box.File(@"b\photo copy.jpg", 4096);
        var actions = new WindowsFileActions();

        Assert.True(actions.ReplaceWithHardLink(keep, duplicate));
        Assert.False(File.Exists(duplicate + ".mop-old"));
        File.WriteAllText(keep, "changed");
        Assert.Equal("changed", File.ReadAllText(duplicate)); // Aynı dosya: biri değişince diğeri de değişir.

        var different = box.File(@"c\other.jpg", 10);
        Assert.False(actions.ReplaceWithHardLink(keep, different)); // Boyut farklı.
        Assert.True(File.Exists(different));
    }

    [Fact]
    public async Task FolderIsCompressedAndUncompressed()
    {
        using var box = new Sandbox();
        var file = box.File(@"logs\big.log", 200_000);
        var actions = new WindowsFileActions();
        var folder = Path.Combine(box.Root, "logs");

        Assert.True(await actions.CompressFolderAsync(folder, compress: true, _ => { }, TestContext.Current.CancellationToken));
        Assert.True(File.GetAttributes(file).HasFlag(FileAttributes.Compressed));
        Assert.True(await actions.CompressFolderAsync(folder, compress: false, _ => { }, TestContext.Current.CancellationToken));
        Assert.False(File.GetAttributes(file).HasFlag(FileAttributes.Compressed));
        Assert.False(await actions.CompressFolderAsync(@"C:\", compress: true, _ => { }, TestContext.Current.CancellationToken));
    }
}
