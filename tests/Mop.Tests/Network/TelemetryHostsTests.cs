using Mop.Core.Network;
using Xunit;

namespace Mop.Tests.Network;

public sealed class TelemetryHostsTests
{
    [Fact]
    public void Apply_and_Remove_preserve_user_entries_and_toggle_cleanly()
    {
        var userEntry = new HostsEntry("127.0.0.1", "mydev.local", "user entry", true);
        IReadOnlyList<HostsEntry> initial = [userEntry];

        Assert.False(TelemetryHosts.IsApplied(initial));

        var applied = TelemetryHosts.Apply(initial);
        Assert.True(TelemetryHosts.IsApplied(applied));
        Assert.Contains(applied, e => e.Hostname == "mydev.local");
        Assert.Equal(1 + TelemetryHosts.Domains.Count, applied.Count);

        var removed = TelemetryHosts.Remove(applied);
        Assert.False(TelemetryHosts.IsApplied(removed));
        Assert.Single(removed);
        Assert.Equal("mydev.local", removed[0].Hostname);
    }

    [Fact]
    public void All_telemetry_domains_are_valid_hostnames()
    {
        Assert.All(TelemetryHosts.Domains, d => Assert.True(HostsFile.IsValid("0.0.0.0", d)));
    }
}
