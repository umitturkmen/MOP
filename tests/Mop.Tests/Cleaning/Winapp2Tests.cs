using System.Diagnostics;
using Mop.Core.Cleaning;
using Mop.Platform.Windows;

namespace Mop.Tests.Cleaning;

public sealed class Winapp2Tests(ITestOutputHelper output)
{
    [Fact]
    public void EntriesBecomeCleanersAndRulesMatchWinapp2Semantics()
    {
        using var box = new Sandbox();
        var app = Path.Combine(box.Root, "App");
        box.File(@"App\a.log");
        box.File(@"App\keep.log");
        box.File(@"App\sub\b.log");
        box.File(@"App\note.txt");
        box.File(@"App\Cache\x.bin");
        box.File(@"App\Cache\deep\y.bin");
        var ini = $"""
            ; comment
            [Test App Logs *]
            LangSecRef=3021
            DetectFile={app}
            FileKey1={app}|*.log|RECURSE
            ExcludeKey1=FILE|{app}\|keep.log

            [Test App Cache *]
            LangSecRef=3021
            DetectFile={app}
            FileKey1={app}\Cache|*|REMOVESELF
            Warning=Be careful.

            [Test App Top Only *]
            Section=My Section
            DetectFile={app}
            FileKey1={app}|*.txt

            [Not Installed *]
            LangSecRef=3021
            DetectFile={box.Root}\Missing
            FileKey1={app}|*.*
            """;
        var platform = new TestPlatform();
        var cleaners = Winapp2Reader.Parse(ini, platform, key => key);

        Assert.Equal(["winapp2_applications", "winapp2_my_section"], cleaners.Select(c => c.Id).Order());
        var apps = cleaners.Single(c => c.Id == "winapp2_applications");
        Assert.Equal(["test_app_logs", "test_app_cache"], apps.Options.Select(o => o.Id));
        Assert.All(cleaners.SelectMany(c => c.Options), o => Assert.Equal(CleanerRisk.Caution, o.Risk));
        Assert.Equal("Be careful.", apps.Options[1].Warning);

        var scanner = new CleanupScanner(platform);
        string Names(CleanerDefinition c, int i) =>
            string.Join(",", scanner.Scan(c, c.Options[i], TestContext.Current.CancellationToken).Files.Select(f => Path.GetRelativePath(app, f.Path)).Order());
        Assert.Equal(@"a.log,sub\b.log", Names(apps, 0));                   // RECURSE + ExcludeKey
        Assert.Equal(@"Cache,Cache\deep,Cache\deep\y.bin,Cache\x.bin", Names(apps, 1)); // REMOVESELF: klasör de gider
        Assert.Equal("note.txt", Names(cleaners.Single(c => c.Id == "winapp2_my_section"), 0)); // alt klasörlere inmez
    }

    /// <summary>Gerçek Winapp2.ini (research klasöründe varsa) bu bilgisayarda yüklenir; sadece okunur.</summary>
    [Fact]
    public void RealWinapp2LoadsForThisComputer()
    {
        var file = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\..\research\MoscaDotTo_Winapp2\Winapp2.ini"));
        if (!File.Exists(file))
            Assert.Skip("Winapp2.ini is not in the research folder.");
        var watch = Stopwatch.StartNew();
        var cleaners = Winapp2Reader.Parse(File.ReadAllText(file), new WindowsCleaningPlatform(), key => key);
        watch.Stop();
        var options = cleaners.SelectMany(c => c.Options).ToList();
        output.WriteLine($"{cleaners.Count} groups, {options.Count} detected entries in {watch.ElapsedMilliseconds} ms");
        foreach (var c in cleaners)
            output.WriteLine($"{c.Label}: {string.Join(" | ", c.Options.Select(o => o.Label))}");
        Assert.NotEmpty(options);
        Assert.Equal(options.Count, options.DistinctBy(o => o.Key).Count());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
    }
}
