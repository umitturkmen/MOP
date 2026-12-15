using Mop.Core.Diagnostics;
using Mop.Platform.Windows.Diagnostics;

namespace Mop.Tests;

public class CrashTests
{
    [Theory]
    [InlineData("0x00000124 (0x0000000000000000, 0xffff)", "0x124")]
    [InlineData("0x0000009f", "0x9F")]
    [InlineData("159", "0x9F")]
    [InlineData("0x0000000a", "0x0A")]
    [InlineData("0", null)]
    [InlineData("", null)]
    public void Bugcheck_codes_are_normalized(string raw, string? expected) => Assert.Equal(expected, BugCheck.Normalize(raw));

    [Fact]
    public void Known_codes_get_an_explanation_key()
    {
        Assert.Equal("bugcheck.0x124", BugCheck.ExplanationKey("0x124"));
        Assert.Equal("bugcheck.other", BugCheck.ExplanationKey("0x12345"));
    }

    [Fact]
    public async Task Crash_history_is_read_without_admin()
    {
        var history = await new WindowsCrashHistory().ReadAsync(90, TestContext.Current.CancellationToken);
        Assert.NotNull(history);
        Assert.All(history.AppCrashes, a => Assert.True(a.Count > 0));
    }
}
