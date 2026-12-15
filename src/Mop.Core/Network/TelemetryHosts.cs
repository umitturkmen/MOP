namespace Mop.Core.Network;

/// <summary>
/// Windows Update, Microsoft Store, oturum açma ve OneDrive gibi temel hizmetlere dokunmadan
/// yalnızca bilinen Microsoft telemetri ve tanılama uç noktalarını hosts üzerinden (0.0.0.0) engeller.
/// Tüm kayıtlar "MOP-Telemetry" yorumu ile işaretlenir ve kullanıcının kendi kayıtlarına dokunmadan geri alınabilir.
/// </summary>
public static class TelemetryHosts
{
    public const string MarkerComment = "MOP-Telemetry";

    public static readonly IReadOnlyList<string> Domains =
    [
        "vortex.data.microsoft.com",
        "vortex-win.data.microsoft.com",
        "telecommand.telemetry.microsoft.com",
        "oca.telemetry.microsoft.com",
        "sqm.telemetry.microsoft.com",
        "watson.telemetry.microsoft.com",
        "watson.microsoft.com",
        "choice.telemetry.microsoft.com",
        "df.telemetry.microsoft.com",
        "reports.wes.df.telemetry.microsoft.com",
        "services.wes.df.telemetry.microsoft.com",
        "sqm.df.telemetry.microsoft.com",
        "telemetry.microsoft.com",
        "telemetry.appex.bing.net",
        "telemetry.urs.microsoft.com",
        "v10.events.data.microsoft.com",
        "v10c.events.data.microsoft.com",
        "v20.events.data.microsoft.com",
        "settings-sandbox.data.microsoft.com",
        "diagnostics.support.microsoft.com",
        "statsfe1.ws.microsoft.com",
        "statsfe2.ws.microsoft.com",
        "survey.watson.microsoft.com",
        "feedback.windows.com",
        "feedback.microsoft-hohm.com",
        "feedback.search.microsoft.com",
        "rad.msn.com",
        "ads.msn.com",
        "ads1.msn.com",
        "adnexus.net",
    ];

    private static readonly HashSet<string> DomainSet = new(Domains, StringComparer.OrdinalIgnoreCase);

    public static bool IsApplied(IEnumerable<HostsEntry> entries)
    {
        var blocked = entries
            .Where(e => e.IsEnabled && DomainSet.Contains(e.Hostname))
            .Select(e => e.Hostname)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        return blocked >= Domains.Count / 2;
    }

    public static IReadOnlyList<HostsEntry> Apply(IReadOnlyList<HostsEntry> current)
    {
        var list = current.Where(e => !IsTelemetryEntry(e)).ToList();
        var existingHosts = list.Select(e => e.Hostname).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var domain in Domains)
        {
            if (!existingHosts.Contains(domain))
                list.Add(new HostsEntry("0.0.0.0", domain, MarkerComment, IsEnabled: true));
        }
        return list;
    }

    public static IReadOnlyList<HostsEntry> Remove(IReadOnlyList<HostsEntry> current) =>
        current.Where(e => !IsTelemetryEntry(e)).ToList();

    private static bool IsTelemetryEntry(HostsEntry e) =>
        string.Equals(e.Comment, MarkerComment, StringComparison.OrdinalIgnoreCase)
        || (DomainSet.Contains(e.Hostname) && e.Ip is "0.0.0.0" or "127.0.0.1");
}
