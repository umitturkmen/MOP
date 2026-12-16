using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.Localization;
using Mop.Platform.Windows;

namespace Mop.Tests.Cleaning;

public class CatalogTests
{
    [Theory]
    [InlineData("windows")]
    [InlineData("linux")]
    [InlineData("macos")]
    public void Every_bundled_definition_parses(string os)
    {
        foreach (var name in CleanerCatalog.ResourceNames)
        {
            using var stream = typeof(CleanerCatalog).Assembly.GetManifestResourceStream(name)!;
            var xml = new StreamReader(stream).ReadToEnd();
            var exception = Record.Exception(() => CleanerMlReader.Parse(xml, os));
            Assert.True(exception is null, $"{name}: {exception?.Message}");
        }
    }

    [Fact]
    public void Windows_catalog_has_bleachbit_and_mop_cleaners_with_unique_keys()
    {
        var cleaners = CleanerCatalog.Load(new WindowsCleaningPlatform());
        Assert.True(cleaners.Count >= 50, $"only {cleaners.Count} cleaners");
        Assert.Contains(cleaners, c => c.Id == "mop_windows" && c.Category == CleanerCategory.System);
        Assert.Contains(cleaners, c => c.Id == "google_chrome" && c.Category == CleanerCategory.Browser);
        Assert.Contains(cleaners, c => c.Id == "mop_dev" && c.Category == CleanerCategory.Developer);

        var keys = cleaners.SelectMany(c => c.Options).Select(o => o.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [Fact]
    public void System_folder_options_require_admin_and_user_folders_do_not()
    {
        var platform = new WindowsCleaningPlatform();
        var windows = CleanerCatalog.Load(platform).Single(c => c.Id == "mop_windows");
        Assert.True(windows.Options.Single(o => o.Id == "windows_tmp").RequiresAdmin);
        Assert.True(windows.Options.Single(o => o.Id == "updates").RequiresAdmin);
        var tmp = windows.Options.Single(o => o.Id == "tmp");
        var expanded = string.Join(", ", tmp.Actions.SelectMany(a => a.Paths).SelectMany(platform.Expander.Expand));
        Assert.False(tmp.RequiresAdmin, $"tmp RequiresAdmin=true; expanded=[{expanded}]");
    }

    [Fact]
    public void Mop_cleaners_have_turkish_and_english_labels()
    {
        foreach (var cleaner in CleanerCatalog.Load(new WindowsCleaningPlatform()).Where(c => c.Id.StartsWith("mop_", StringComparison.Ordinal)))
        {
            foreach (var language in Loc.Supported)
            {
                Assert.Contains($"cleaner.{cleaner.Id}", Loc.Keys(language));
                foreach (var option in cleaner.Options)
                    Assert.Contains($"cleaner.{cleaner.Id}.{option.Id}", Loc.Keys(language));
            }
        }
    }

    [Fact]
    public async Task Admin_options_are_sent_to_the_elevated_process_by_key_only()
    {
        using var box = new Sandbox();
        box.File(@"sys\a.bin", 10);
        var platform = new TestPlatform { AdminPaths = _ => true };
        var elevation = new FakeElevation();
        var service = new CleanupService(platform, elevation);
        var cleaner = new CleanerDefinition
        {
            Id = "t",
            Label = "T",
            Options = [new CleanerOption { Id = "o", Label = "O", Key = "t/o", RequiresAdmin = true,
                Actions = [new CleanerAction("delete", "walk.all", [Path.Combine(box.Root, "sys")])] }],
        };

        var scans = await service.AnalyzeAsync([(cleaner, cleaner.Options[0])], cancellationToken: TestContext.Current.CancellationToken);
        var report = await service.CleanAsync(scans, TestContext.Current.CancellationToken);

        Assert.Equal(["t/o"], elevation.RequestedKeys);
        Assert.Equal(1234, report.BytesFreed);
        Assert.True(File.Exists(Path.Combine(box.Root, @"sys\a.bin")), "not deleted by the unelevated process");
    }

    [Fact]
    public async Task Declined_elevation_is_reported()
    {
        var platform = new TestPlatform();
        var service = new CleanupService(platform, new FakeElevation { Decline = true });
        var cleaner = new CleanerDefinition
        {
            Id = "t",
            Label = "T",
            Options = [new CleanerOption { Id = "o", Label = "O", Key = "t/o", RequiresAdmin = true, Actions = [] }],
        };
        var report = await service.CleanAsync([new OptionScanResult(cleaner, cleaner.Options[0])], TestContext.Current.CancellationToken);
        Assert.True(report.ElevationDeclined);
    }

    private sealed class FakeElevation : IElevation
    {
        public bool Decline { get; init; }
        public List<string> RequestedKeys { get; } = [];
        public bool IsElevated => false;

        public Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
        {
            if (Decline)
                throw new OperationCanceledException();
            var request = System.Text.Json.JsonSerializer.Deserialize(File.ReadAllText(arguments[0]), CleanupJsonContext.Default.CleanRequest)!;
            RequestedKeys.AddRange(request.OptionKeys);
            File.WriteAllText(arguments[1], System.Text.Json.JsonSerializer.Serialize(
                new CleanReport { BytesFreed = 1234, ItemsDeleted = 1 }, CleanupJsonContext.Default.CleanReport));
            return Task.FromResult(ElevatedCommand.Ok);
        }
    }
}
