using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

public class PathTests
{
    private static readonly PathExpander Expander = new(
        new Dictionary<string, IReadOnlyList<string>> { ["ProgramFiles"] = [@"C:\PF", @"C:\PF86"] },
        caseInsensitive: true);

    [Fact]
    public void Environment_variables_in_every_style_are_expanded()
    {
        var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        Assert.Equal([local + @"\x"], Expander.Expand(@"%LocalAppData%\x"));
        Assert.Equal([local + @"\x"], Expander.Expand(@"$localappdata\x"));
        Assert.Equal([local + @"\x"], Expander.Expand(@"${LOCALAPPDATA}/x"));
        Assert.Equal([Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\.cache"], Expander.Expand(@"~\.cache"));
    }

    [Fact]
    public void Multi_value_variable_gives_one_path_per_value() =>
        Assert.Equal([@"C:\PF\App", @"C:\PF86\App"], Expander.Expand(@"%ProgramFiles%\App"));

    [Fact]
    public void Real_folder_names_starting_with_dollar_are_kept() =>
        Assert.Equal([@"C:\$Recycle.Bin\x"], Expander.Expand(@"C:\$Recycle.Bin\x"));

    [Fact]
    public void Unknown_variable_stays_literal_and_is_then_refused_by_the_guard()
    {
        var expanded = Expander.Expand(@"%NoSuchVariable%\x").Single();
        Assert.False(new PathGuard([], [], true).CanDelete(expanded));
    }

    [Theory]
    [InlineData("*.log", "setup.log", true)]
    [InlineData("*.log", "setup.txt", false)]
    [InlineData("thumbcache_*.db", "THUMBCACHE_256.db", true)]
    [InlineData("Profile ?", "Profile 1", true)]
    [InlineData("[ab].txt", "c.txt", false)]
    public void Glob_segments_match_like_python(string pattern, string name, bool expected) =>
        Assert.Equal(expected, System.Text.RegularExpressions.Regex.IsMatch(name, Glob.ToRegex(pattern),
            System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    [Fact]
    public void Glob_expands_across_folders()
    {
        using var box = new Sandbox();
        box.File(@"Profile 1\Cache\a");
        box.File(@"Profile 2\Cache\b");
        box.File(@"Other\Cache\c");
        var matches = Glob.Expand(Path.Combine(box.Root, @"Profile *\Cache"), caseInsensitive: true).ToList();
        Assert.Equal(2, matches.Count);
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"relative\path")]
    [InlineData(@"C:\Users\x\AppData\Local\Temp\..\..\Documents")]
    public void Roots_relative_paths_and_escapes_are_refused(string path) =>
        Assert.False(new PathGuard([], [], true).CanDelete(path));

    [Fact]
    public void Protected_trees_and_exact_folders_are_refused()
    {
        var guard = new PathGuard([@"C:\Users\x\AppData\Local\Temp"], [@"C:\Users\x\Documents"], caseInsensitive: true);
        Assert.False(guard.CanDelete(@"C:\Users\x\Documents"));
        Assert.False(guard.CanDelete(@"c:\users\x\documents\tez.docx"));
        Assert.False(guard.CanDelete(@"C:\Users\x\AppData\Local\Temp"));
        Assert.True(guard.CanDelete(@"C:\Users\x\AppData\Local\Temp\setup.tmp"));
        Assert.True(guard.CanDelete(@"C:\Users\x\DocumentsBackup\a")); // Ad benzerliği koruma sayılmaz.
    }
}

public class ExclusionTests
{
    [Fact]
    public void User_exclusions_protect_a_folder_and_everything_inside()
    {
        var guard = new PathGuard([], [], caseInsensitive: true);
        Assert.True(guard.CanDelete(@"C:\Users\x\AppData\Local\Game\cache\a.bin"));

        guard.SetUserExclusions([@"C:\Users\x\AppData\Local\Game"]);

        Assert.False(guard.CanDelete(@"C:\Users\x\AppData\Local\Game\cache\a.bin"));
        Assert.True(guard.CanDelete(@"C:\Users\x\AppData\Local\Other\a.bin"));
    }
}
