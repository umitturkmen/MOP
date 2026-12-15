namespace Mop.Core.Network;

public sealed record DnsProvider(string Id, string Name, string Primary, string Secondary, string? DohTemplate = null);

public sealed record AdapterDns(string Adapter, IReadOnlyList<string> Servers);

public static class DnsProviders
{
    /// <summary>optimizer, Sophia ve winutil'in önerdiği genel DNS sunucuları ve DoH şablonları.</summary>
    public static readonly IReadOnlyList<DnsProvider> All =
    [
        new("cloudflare", "Cloudflare", "1.1.1.1", "1.0.0.1", "https://cloudflare-dns.com/dns-query"),
        new("google", "Google", "8.8.8.8", "8.8.4.4", "https://dns.google/dns-query"),
        new("quad9", "Quad9", "9.9.9.9", "149.112.112.112", "https://dns.quad9.net/dns-query"),
        new("adguard", "AdGuard", "94.140.14.14", "94.140.15.15", "https://dns.adguard-dns.com/dns-query"),
        new("opendns", "OpenDNS", "208.67.222.222", "208.67.220.220", "https://doh.opendns.com/dns-query"),
    ];
}

public interface INetworkTools
{
    bool SupportsDoh { get; }

    Task<IReadOnlyList<AdapterDns>?> GetDnsAsync(CancellationToken cancellationToken = default);

    /// <summary>Ortalama gecikme (ms); yanıt yoksa null.</summary>
    Task<double?> PingAsync(string host, int count = 4, CancellationToken cancellationToken = default);

    /// <summary>Etkin bağlantıların DNS'ini değiştirir; providerId null ise otomatiğe (DHCP) döner. Yönetici ister.</summary>
    Task<bool> SetDnsAsync(string? providerId, bool enableDoh = false, CancellationToken cancellationToken = default);
}
