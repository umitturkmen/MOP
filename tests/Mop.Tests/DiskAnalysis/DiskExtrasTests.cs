using System.Diagnostics;
using Mop.Core.DiskAnalysis;
using Mop.Tests.Cleaning;

namespace Mop.Tests.DiskAnalysis;

public sealed class DiskExtrasTests
{
    private static async Task<DiskNode> ScanSample(Sandbox box)
    {
        box.File(@"Videos\holiday.mp4", 5000);
        box.File(@"Videos\clip.MKV", 3000);
        box.File(@"Docs\report.pdf", 100);
        box.File(@"Docs\Deep\Ünlü dosya.txt", 10);
        box.File("empty.bin", 0);
        return await DiskScanner.ScanAsync(box.Root, cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SearchByWildcardTextRegexSizeAndType()
    {
        using var box = new Sandbox();
        var root = await ScanSample(box);
        Assert.Equal(["holiday.mp4"], DiskSearch.Find(root, new SearchQuery("*.mp4")).Select(f => Path.GetFileName(f.Path)));
        Assert.Equal(["Ünlü dosya.txt"], DiskSearch.Find(root, new SearchQuery("ünlü")).Select(f => Path.GetFileName(f.Path)));
        Assert.Equal(2, DiskSearch.Find(root, new SearchQuery(null, Group: "video")).Count);
        Assert.Equal(["holiday.mp4"], DiskSearch.Find(root, new SearchQuery(null, MinBytes: 4000)).Select(f => Path.GetFileName(f.Path)));
        Assert.Equal(["clip.MKV"], DiskSearch.Find(root, new SearchQuery(@"^c.*\.mkv$", Regex: true)).Select(f => Path.GetFileName(f.Path)));
        Assert.ThrowsAny<ArgumentException>(() => DiskSearch.Find(root, new SearchQuery("([", Regex: true)));
    }

    [Fact]
    public async Task SnapshotRoundTripKeepsTreeAndSizes()
    {
        using var box = new Sandbox();
        var root = await ScanSample(box);
        using var stream = new MemoryStream();
        DiskSnapshot.Save(root, stream);
        stream.Position = 0;
        var loaded = DiskSnapshot.Load(stream);

        Assert.Equal(root.FullPath, loaded.FullPath);
        Assert.Equal(root.Size, loaded.Size);
        Assert.Equal(root.FileCount, loaded.FileCount);
        Assert.Equal(DiskQueries.AllFiles(root).Order(), DiskQueries.AllFiles(loaded).Order());
        Assert.Throws<InvalidDataException>(() => DiskSnapshot.Load(new MemoryStream([1, 2, 3])));
    }

    [Fact]
    public void BrokenShortcutsAreFoundButValidOnesAreNot()
    {
        using var box = new Sandbox();
        var target = box.File(@"Target\app.exe");
        var gone = Path.Combine(box.Root, "Target", "removed.exe");
        var good = Path.Combine(box.Root, "good.lnk");
        var broken = Path.Combine(box.Root, "broken.lnk");
        // Windows Script Host ile gerçek .lnk dosyaları; hedef sonra silinir.
        box.File(@"Target\removed.exe");
        var script = $"$s=New-Object -ComObject WScript.Shell; foreach($p in @(@('{good}','{target}'),@('{broken}','{gone}'))){{ $l=$s.CreateShortcut($p[0]); $l.TargetPath=$p[1]; $l.Save() }}";
        using (var ps = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", script]) { CreateNoWindow = true })!)
            ps.WaitForExit();
        File.Delete(gone);

        Assert.Equal(target, ShellLink.ReadTarget(File.ReadAllBytes(good)), ignoreCase: true);
        var found = Assert.Single(BrokenShortcuts.Find(BrokenShortcuts.ShortcutsIn(box.Root)));
        Assert.Equal(broken, found.Path, ignoreCase: true);
        Assert.Equal(gone, found.Target, ignoreCase: true);
        Assert.Null(ShellLink.ReadTarget([1, 2, 3]));
    }
}
