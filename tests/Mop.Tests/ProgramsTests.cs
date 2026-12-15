using Mop.Platform.Windows.Programs;
using Mop.Platform.Windows.Startup;

namespace Mop.Tests;

public class UninstallCommandTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\App\\unins000.exe\" /LOG", "C:\\Program Files\\App\\unins000.exe", "/LOG")]
    [InlineData("C:\\Program Files\\App\\uninstall.exe /S", "C:\\Program Files\\App\\uninstall.exe", "/S")]
    [InlineData("MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}", "MsiExec.exe", "/I{12345678-1234-1234-1234-123456789ABC}")]
    public void Commands_are_split_even_without_quotes(string command, string file, string arguments) =>
        Assert.Equal((file, arguments), UninstallCommand.Split(command));

    [Theory]
    [InlineData("MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}", "MsiExec.exe /X{12345678-1234-1234-1234-123456789ABC} /qn /norestart")]
    [InlineData("\"C:\\Program Files\\App\\unins001.exe\"", "\"C:\\Program Files\\App\\unins001.exe\" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART")]
    [InlineData("C:\\Apps\\Tool\\Uninstall.exe", "\"C:\\Apps\\Tool\\Uninstall.exe\" /S")]
    [InlineData("\"C:\\Apps\\Custom\\remove-me.exe\" --ui", null)]
    public void Quiet_variant_is_derived_for_known_installers(string command, string? expected) =>
        Assert.Equal(expected, UninstallCommand.Quiet(command));
}

public class WingetParserTests
{
    private static string Row(params string[] cells) =>
        cells[0].PadRight(28) + cells[1].PadRight(28) + cells[2].PadRight(13) + cells[3].PadRight(16) + cells[4];

    [Fact]
    public void Turkish_output_is_parsed_by_column_position()
    {
        var output = string.Join("\r\n",
            "   -",
            Row("Ad", "Kimlik", "Sürüm", "Kullanılabilir", "Kaynak"),
            new string('-', 90),
            Row("Microsoft Visual Studio C…", "Microsoft.VisualStudioCode", "1.95.0", "1.96.2", "winget"),
            Row("7-Zip 23.01 (x64)", "7zip.7zip", "23.01", "24.09", "winget"),
            "2 yükseltme mevcut.");

        var updates = WingetParser.ParseUpgrades(output);

        Assert.Equal(2, updates.Count);
        Assert.Equal("Microsoft.VisualStudioCode", updates[0].Id);
        Assert.Equal("7zip.7zip", updates[1].Id);
        Assert.Equal("24.09", updates[1].Available);
    }

    [Fact]
    public void Rows_whose_name_spills_into_the_id_column_are_skipped_not_misread()
    {
        var output = string.Join("\n",
            Row("Ad", "Kimlik", "Sürüm", "Kullanılabilir", "Kaynak"),
            new string('-', 90),
            "Microsoft Visual Studio Code Long Name Microsoft.VSCode 1.0 2.0 winget");
        Assert.Empty(WingetParser.ParseUpgrades(output));
    }

    [Fact]
    public void Output_without_a_table_gives_nothing() =>
        Assert.Empty(WingetParser.ParseUpgrades("Yükseltme bulunamadı."));
}

public class StartupApprovedTests
{
    [Fact]
    public void Missing_value_means_enabled() => Assert.True(StartupApproved.IsEnabled(null));

    [Fact]
    public void Round_trip_matches_task_manager_format()
    {
        var disabled = StartupApproved.Encode(false, new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(12, disabled.Length);
        Assert.Equal(0x03, disabled[0]);
        Assert.False(StartupApproved.IsEnabled(disabled));
        Assert.True(StartupApproved.IsEnabled(StartupApproved.Encode(true, DateTime.UtcNow)));
        Assert.True(StartupApproved.IsEnabled([0x06, 0, 0, 0]));
    }
}

public class WindowsProgramsIntegrationTests
{
    private sealed class NoElevation : Mop.Core.Abstractions.IElevation
    {
        public bool IsElevated => false;
        public Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("no elevation in tests");
    }

    [Fact]
    public async Task Installed_programs_are_listed_without_hidden_components()
    {
        var apps = await new WindowsAppInventory(new NoElevation(), new Mop.Platform.Windows.WindowsFileActions())
            .ListAsync(TestContext.Current.CancellationToken);

        var desktop = apps.Where(a => a.Source == Mop.Core.Programs.AppSource.Desktop && !a.IsSystemComponent && !a.IsUnregistered && !a.HasMissingUninstaller).ToList();
        Assert.NotEmpty(desktop);
        Assert.All(desktop, a => Assert.False(string.IsNullOrWhiteSpace(a.UninstallCommand)));
        Assert.Contains(apps, a => a.Source == Mop.Core.Programs.AppSource.Store);
        var visible = Mop.Core.Programs.ProgramFilterEngine.FilterAndSort(apps, new Mop.Core.Programs.ProgramFilterOptions());
        Assert.DoesNotContain(visible, a => a.IsSystemComponent);
    }

    [Fact]
    public async Task Winget_is_reachable_and_its_table_is_read()
    {
        var updates = await new WindowsAppInventory(new NoElevation(), new Mop.Platform.Windows.WindowsFileActions())
            .ListUpdatesAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(updates); // null: winget çalışmadı (bir keresinde "hepsi güncel" diye yutulmuştu).
        Assert.All(updates, u => Assert.DoesNotContain(' ', u.Id));
    }

    [Fact]
    public void Bloat_catalog_loads_in_both_languages()
    {
        foreach (var language in new[] { "tr", "en" })
        {
            var catalog = BloatCatalog.Load(language);
            Assert.True(catalog.Count > 150);
            Assert.Equal(Mop.Core.Programs.BloatRating.Safe, catalog["Microsoft.BingNews"].Rating);
            Assert.Equal(Mop.Core.Programs.BloatRating.Unsafe, catalog["Microsoft.WindowsStore"].Rating);
            Assert.False(string.IsNullOrEmpty(catalog["Microsoft.BingNews"].FriendlyName));
        }
    }

    [Theory]
    [InlineData("7-Zip 23.01 (x64)", new[] { "7-Zip 23.01 (x64)", "7-Zip 23.01", "7-Zip" })]
    [InlineData("Visual Studio Code - Insiders", new[] { "Visual Studio Code - Insiders" })]
    public void Leftover_candidate_names_are_conservative(string name, string[] expected) =>
        Assert.Equal(expected, WindowsAppInventory.CandidateNames(name));

    [Fact]
    public void Program_roots_and_personal_folders_are_never_leftovers()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Assert.False(WindowsAppInventory.IsSafeFolder(programFiles));
        Assert.False(WindowsAppInventory.IsSafeFolder(Path.Combine(programFiles, "Common Files")));
        Assert.False(WindowsAppInventory.IsSafeFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
        Assert.False(WindowsAppInventory.IsSafeFolder(Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
        Assert.True(WindowsAppInventory.IsSafeFolder(Path.Combine(programFiles, "SomeVendorApp")));
    }

    [Fact]
    public void Startup_items_can_be_listed()
    {
        var items = new WindowsStartupManager(null).List();
        Assert.All(items, i => Assert.False(string.IsNullOrEmpty(i.Name)));
    }
}

public class AppCatalogTests
{
    [Fact]
    public void Winutil_catalog_loads_with_winget_ids()
    {
        var apps = AppCatalog.Load();
        Assert.True(apps.Count >= 200, $"{apps.Count} apps");
        Assert.Contains(apps, a => a.WingetId == "7zip.7zip" && a.OpenSource);
        Assert.All(apps, a => Assert.DoesNotContain(' ', a.WingetId));
    }

    [Fact]
    public void Installed_ids_are_read_from_the_list_table()
    {
        var output = string.Join("\n",
            "Name".PadRight(30) + "Id".PadRight(30) + "Version".PadRight(12) + "Source",
            new string('-', 80),
            "7-Zip 24.09 (x64)".PadRight(30) + "7zip.7zip".PadRight(30) + "24.09".PadRight(12) + "winget",
            "Some MSIX app".PadRight(30) + "MSIX\\Some.App_1.0_x64__abc".PadRight(30) + "1.0");
        var ids = WingetParser.ParseIds(output);
        Assert.Contains("7zip.7zip", ids);
        Assert.Contains("MSIX\\Some.App_1.0_x64__abc", ids);
    }

    [Fact]
    public async Task Winget_list_works_on_this_machine()
    {
        var ids = await new WindowsAppInventory(new WindowsProgramsIntegrationTestsElevation(), new Mop.Platform.Windows.WindowsFileActions())
            .ListInstalledIdsAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(ids);
        Assert.NotEmpty(ids);
    }
}

internal sealed class WindowsProgramsIntegrationTestsElevation : Mop.Core.Abstractions.IElevation
{
    public bool IsElevated => false;
    public Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("no elevation in tests");
}
