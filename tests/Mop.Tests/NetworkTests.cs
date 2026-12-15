using Mop.Platform.Windows.Network;

namespace Mop.Tests;

public class NetworkTests
{
    [Fact]
    public async Task Current_dns_is_read_without_admin()
    {
        var adapters = await new WindowsNetworkTools(null).GetDnsAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(adapters);
    }

    [Fact]
    public async Task Localhost_answers_ping()
    {
        var ms = await new WindowsNetworkTools(null).PingAsync("127.0.0.1", 2, TestContext.Current.CancellationToken);
        Assert.NotNull(ms);
    }

    [Fact]
    public void Elevated_dns_change_rejects_unknown_providers() =>
        Assert.Equal(Mop.Core.Abstractions.ElevatedCommand.Failed, WindowsNetworkTools.ApplyElevated("evil; Remove-Item C:\\"));
}
