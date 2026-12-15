using Mop.Core.Network;
using Xunit;

namespace Mop.Tests.Network;

public sealed class AppFirewallTests
{
    [Theory]
    [InlineData(@"C:\Program Files\App\app.exe", true)]
    [InlineData(@"C:\Program Files\App\app.dll", false)]
    [InlineData("relative.exe", false)]
    [InlineData(@"C:\Bad\app.exe;calc", false)]
    [InlineData("", false)]
    public void IsValidProgramPath_enforces_exe_and_safety(string path, bool expected)
    {
        Assert.Equal(expected, AppFirewallPolicy.IsValidProgramPath(path));
    }

    [Fact]
    public void BuildRuleName_creates_stable_mop_prefixed_rule_name()
    {
        var name1 = AppFirewallPolicy.BuildRuleName(@"C:\Apps\My App\client.exe");
        var name2 = AppFirewallPolicy.BuildRuleName(@"c:\apps\my app\client.exe");
        var name3 = AppFirewallPolicy.BuildRuleName(@"D:\Other\client.exe");

        Assert.True(AppFirewallPolicy.IsMopRuleName(name1));
        Assert.Equal(name1, name2);
        Assert.NotEqual(name1, name3);
        Assert.False(AppFirewallPolicy.IsMopRuleName("CoreNet-ICMP"));
    }
}
