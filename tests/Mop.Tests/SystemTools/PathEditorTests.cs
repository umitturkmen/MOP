using Mop.Core.SystemTools;
using Xunit;

namespace Mop.Tests.SystemTools;

public sealed class PathEditorTests
{
    [Fact]
    public void Parse_marks_missing_and_duplicate_entries()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            @"C:\Windows\System32",
            @"C:\Tools",
        };

        var parsed = PathEditor.Parse(
            @"%SystemRoot%\System32;C:\Missing;C:\Tools\;C:\Tools",
            expandEnv: s => s.Replace("%SystemRoot%", @"C:\Windows", StringComparison.OrdinalIgnoreCase),
            directoryExists: p => existing.Contains(p.TrimEnd('\\')));

        Assert.Equal(4, parsed.Count);
        Assert.True(parsed[0].Exists);
        Assert.False(parsed[0].IsDuplicate);
        Assert.False(parsed[1].Exists);
        Assert.True(parsed[2].Exists);
        Assert.False(parsed[2].IsDuplicate);
        Assert.True(parsed[3].IsDuplicate);
    }

    [Fact]
    public void Move_reorders_entries_and_clamps_bounds()
    {
        string[] list = ["A", "B", "C"];
        Assert.Equal(["B", "A", "C"], PathEditor.Move(list, 1, -1));
        Assert.Equal(["A", "C", "B"], PathEditor.Move(list, 1, 1));
        Assert.Equal(["A", "B", "C"], PathEditor.Move(list, 0, -1));
        Assert.Equal(["A", "B", "C"], PathEditor.Move(list, 2, 1));
    }

    [Fact]
    public void RemoveMissing_and_RemoveDuplicates_filter_correctly()
    {
        var entries = new[]
        {
            new PathEntry(@"C:\A", @"C:\A", true, false),
            new PathEntry(@"C:\Missing", @"C:\Missing", false, false),
            new PathEntry(@"C:\A", @"C:\A", true, true),
        };

        Assert.Equal([@"C:\A", @"C:\A"], PathEditor.RemoveMissing(entries));
        Assert.Equal([@"C:\A", @"C:\Missing"], PathEditor.RemoveDuplicates(entries));
    }

    [Fact]
    public void Format_rejects_semicolons_and_blank_entries()
    {
        var formatted = PathEditor.Format([@"C:\A", " ", @"C:\Bad;Path", @"C:\B"]);
        Assert.Equal(@"C:\A;C:\B", formatted);
    }
}
