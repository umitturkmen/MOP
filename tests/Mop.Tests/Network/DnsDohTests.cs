using Mop.Core.Network;
using Mop.Platform.Windows.Network;
using Xunit;

namespace Mop.Tests.Network;

public sealed class DnsDohTests
{
    [Fact]
    public void All_providers_have_https_doh_templates()
    {
        Assert.All(DnsProviders.All, p =>
        {
            Assert.NotNull(p.DohTemplate);
            Assert.StartsWith("https://", p.DohTemplate);
        });
    }

    [Theory]
    [InlineData("auto", true, null, false)]
    [InlineData("cloudflare", true, "cloudflare", false)]
    [InlineData("cloudflare+doh", true, "cloudflare", true)]
    [InlineData("quad9+doh", true, "quad9", true)]
    [InlineData("evil;rm -rf+doh", false, null, false)]
    [InlineData("unknown", false, null, false)]
    public void Token_decoding_only_accepts_known_providers(string token, bool valid, string? expectedId, bool expectedDoh)
    {
        var ok = WindowsNetworkTools.TryDecodeToken(token, out var id, out var doh);
        Assert.Equal(valid, ok);
        if (valid)
        {
            Assert.Equal(expectedId, id);
            Assert.Equal(expectedDoh, doh);
        }
    }

    [Fact]
    public void BuildApplyScript_includes_doh_template_when_enabled()
    {
        var cf = DnsProviders.All.First(p => p.Id == "cloudflare");
        var withDoh = WindowsNetworkTools.BuildApplyScript(cf, enableDoh: true);
        var withoutDoh = WindowsNetworkTools.BuildApplyScript(cf, enableDoh: false);
        var auto = WindowsNetworkTools.BuildApplyScript(null, enableDoh: false);

        Assert.Contains("https://cloudflare-dns.com/dns-query", withDoh);
        Assert.Contains("Set-DnsClientDohServerAddress", withDoh);
        Assert.DoesNotContain("Set-DnsClientDohServerAddress", withoutDoh);
        Assert.Contains("-ResetServerAddresses", auto);
        Assert.Contains("-AutoUpgrade $false", auto);
    }
}
