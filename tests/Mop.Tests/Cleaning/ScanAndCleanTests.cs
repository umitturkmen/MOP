using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

public class ScanAndCleanTests
{
    private static CleanerDefinition Cleaner(params CleanerAction[] actions) => new()
    {
        Id = "test",
        Label = "Test",
        Options = [new CleanerOption { Id = "opt", Label = "Opt", Actions = actions, Key = "test/opt" }],
    };

    private static CleanerAction Delete(string search, string path, int? olderThanDays = null, string? regex = null) =>
        new("delete", search, [path], Regex: regex, OlderThanDays: olderThanDays);

    private static OptionScanResult Scan(ICleaningPlatform platform, CleanerDefinition cleaner) =>
        new CleanupScanner(platform).Scan(cleaner, cleaner.Options[0]);

    [Fact]
    public void Walk_all_finds_files_and_folders_but_not_the_top()
    {
        using var box = new Sandbox();
        box.File(@"cache\a.bin", 100);
        box.File(@"cache\sub\b.bin", 50);

        var scan = Scan(new TestPlatform(), Cleaner(Delete("walk.all", Path.Combine(box.Root, "cache"))));

        Assert.Equal(150, scan.Bytes);
        Assert.Equal(2, scan.ItemCount);
        Assert.Contains(scan.Files, f => f.IsDirectory && f.Path.EndsWith(@"cache\sub", StringComparison.Ordinal));
        Assert.DoesNotContain(scan.Files, f => f.Path == Path.Combine(box.Root, "cache"));
    }

    [Fact]
    public void Walk_files_leaves_folders_alone()
    {
        using var box = new Sandbox();
        box.File(@"logs\sub\a.log");
        var scan = Scan(new TestPlatform(), Cleaner(Delete("walk.files", Path.Combine(box.Root, "logs"))));
        Assert.All(scan.Files, f => Assert.False(f.IsDirectory));
        Assert.Single(scan.Files);
    }

    [Fact]
    public void Junctions_are_never_followed_nor_deleted()
    {
        using var box = new Sandbox();
        var precious = box.File(@"precious\thesis.docx", 500);
        box.File(@"cache\junk.tmp", 10);
        box.Junction(Path.Combine(box.Root, @"cache\link"), Path.Combine(box.Root, "precious"));

        var platform = new TestPlatform();
        var scan = Scan(platform, Cleaner(Delete("walk.all", Path.Combine(box.Root, "cache"))));
        Assert.DoesNotContain(scan.Files, f => f.Path.Contains("link", StringComparison.Ordinal));

        new CleanupExecutor(platform).Execute([scan], TestContext.Current.CancellationToken);

        Assert.True(File.Exists(precious));
        Assert.True(Directory.Exists(Path.Combine(box.Root, @"cache\link")));
        Assert.False(File.Exists(Path.Combine(box.Root, @"cache\junk.tmp")));
    }

    [Fact]
    public void Older_than_keeps_recent_files()
    {
        using var box = new Sandbox();
        box.File(@"tmp\old.tmp", 10, DateTime.UtcNow.AddDays(-3));
        box.File(@"tmp\new.tmp", 10);
        var scan = Scan(new TestPlatform(), Cleaner(Delete("walk.all", Path.Combine(box.Root, "tmp"), olderThanDays: 1)));
        Assert.Equal(["old.tmp"], scan.Files.Select(f => Path.GetFileName(f.Path)));
    }

    [Fact]
    public void Regex_filters_by_file_name()
    {
        using var box = new Sandbox();
        box.File(@"d\keep.dat");
        box.File(@"d\drop.log");
        var scan = Scan(new TestPlatform(), Cleaner(Delete("walk.files", Path.Combine(box.Root, "d"), regex: @"\.log$")));
        Assert.Equal(["drop.log"], scan.Files.Select(f => Path.GetFileName(f.Path)));
    }

    [Fact]
    public void Glob_search_finds_matching_files()
    {
        using var box = new Sandbox();
        box.File("thumbcache_32.db", 7);
        box.File("thumbcache_96.db", 7);
        box.File("other.db", 7);
        var scan = Scan(new TestPlatform(), Cleaner(Delete("glob", Path.Combine(box.Root, "thumbcache_*.db"))));
        Assert.Equal(14, scan.Bytes);
    }

    [Fact]
    public void Protected_folders_are_skipped_even_if_a_cleaner_names_them()
    {
        using var box = new Sandbox();
        var documents = box.Dir("Documents");
        box.File(@"Documents\cv.pdf");
        var platform = new TestPlatform(documents);

        var scan = Scan(platform, Cleaner(Delete("walk.all", documents)));

        Assert.Empty(scan.Files);
    }

    [Fact]
    public void Clean_deletes_read_only_files_and_empty_folders_and_reports_bytes()
    {
        using var box = new Sandbox();
        var readOnly = box.File(@"c\sub\ro.bin", 40);
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        box.File(@"c\a.bin", 60);
        var platform = new TestPlatform();

        var scan = Scan(platform, Cleaner(Delete("walk.all", Path.Combine(box.Root, "c"))));
        var report = new CleanupExecutor(platform).Execute([scan], TestContext.Current.CancellationToken);

        Assert.Equal(100, report.BytesFreed);
        Assert.Equal(2, report.ItemsDeleted);
        Assert.Equal(0, report.ItemsFailed);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(box.Root, "c")));
        Assert.True(Directory.Exists(Path.Combine(box.Root, "c")), "the top folder itself stays");
    }

    [Fact]
    public void Files_in_use_are_counted_as_failed_not_crashed()
    {
        using var box = new Sandbox();
        var locked = box.File(@"c\locked.bin", 10);
        var platform = new TestPlatform();
        var scan = Scan(platform, Cleaner(Delete("walk.all", Path.Combine(box.Root, "c"))));

        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var report = new CleanupExecutor(platform).Execute([scan], TestContext.Current.CancellationToken);
            Assert.Equal(1, report.ItemsFailed);
            Assert.Equal(0, report.BytesFreed);
        }
    }
}
