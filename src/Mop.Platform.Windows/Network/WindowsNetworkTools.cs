using System.Net.NetworkInformation;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Network;

namespace Mop.Platform.Windows.Network;

internal sealed record AdapterDto(string? Alias, string[]? Servers);

[JsonSerializable(typeof(AdapterDto[]))]
internal sealed partial class NetworkJsonContext : JsonSerializerContext;

public sealed class WindowsNetworkTools(IElevation? elevation) : INetworkTools
{
    public const string ElevatedCommandName = "dns";

    /// <summary>Windows 11 (derleme 22000+) yerleşik DNS-over-HTTPS destekler.</summary>
    public bool SupportsDoh => Environment.OSVersion.Version.Build >= 22000;

    public async Task<IReadOnlyList<AdapterDns>?> GetDnsAsync(CancellationToken cancellationToken = default)
    {
        // Sadece ağ geçidi olan (gerçekten internete çıkan) bağlantılar.
        const string script =
            "ConvertTo-Json -Compress -InputObject @(Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | " +
            "ForEach-Object { [pscustomobject]@{ Alias=$_.InterfaceAlias; Servers=@($_.DNSServer | Where-Object { $_.AddressFamily -eq 2 } | ForEach-Object { $_.ServerAddresses }) } })";
        var adapters = await PowerShellJson.RunAsync(script, NetworkJsonContext.Default.AdapterDtoArray, cancellationToken);
        return adapters?.Select(a => new AdapterDns(a.Alias ?? "?", a.Servers ?? [])).ToList();
    }

    public async Task<double?> PingAsync(string host, int count = 4, CancellationToken cancellationToken = default)
    {
        using var ping = new Ping();
        var times = new List<long>();
        for (var i = 0; i < count; i++)
        {
            try
            {
                var reply = await ping.SendPingAsync(host, TimeSpan.FromSeconds(2), cancellationToken: cancellationToken);
                if (reply.Status == IPStatus.Success)
                    times.Add(reply.RoundtripTime);
            }
            catch (PingException)
            {
                return null;
            }
        }
        return times.Count == 0 ? null : times.Average();
    }

    public async Task<bool> SetDnsAsync(string? providerId, bool enableDoh = false, CancellationToken cancellationToken = default)
    {
        var token = EncodeToken(providerId, enableDoh);
        if (elevation is null || elevation.IsElevated)
            return Apply(providerId, enableDoh);
        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, [token], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Yetkili süreçte: sadece bilinen sağlayıcılardan biri (+doh isteğe bağlı) ya da "auto" kabul edilir.</summary>
    public static int ApplyElevated(string token)
    {
        if (!TryDecodeToken(token, out var providerId, out var enableDoh))
            return ElevatedCommand.Failed;
        return Apply(providerId, enableDoh) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    internal static string EncodeToken(string? providerId, bool enableDoh) =>
        providerId is null ? "auto" : enableDoh ? $"{providerId}+doh" : providerId;

    internal static bool TryDecodeToken(string token, out string? providerId, out bool enableDoh)
    {
        providerId = null;
        enableDoh = false;
        if (token == "auto")
            return true;
        if (token.EndsWith("+doh", StringComparison.Ordinal))
        {
            enableDoh = true;
            providerId = token[..^4];
        }
        else
        {
            providerId = token;
        }
        var id = providerId;
        return DnsProviders.All.Any(p => p.Id == id);
    }

    internal static string BuildApplyScript(DnsProvider? provider, bool enableDoh)
    {
        var servers = provider is null ? "-ResetServerAddresses" : $"-ServerAddresses @('{provider.Primary}','{provider.Secondary}')";
        var dohPart = "";
        if (provider is not null && enableDoh && !string.IsNullOrEmpty(provider.DohTemplate))
        {
            // Windows 11 DoH şablonu: varsa güncelle, yoksa ekle.
            dohPart =
                $"if (Get-Command Set-DnsClientDohServerAddress -ErrorAction SilentlyContinue) {{ " +
                $"foreach ($ip in @('{provider.Primary}','{provider.Secondary}')) {{ " +
                $"if (Get-DnsClientDohServerAddress -ServerAddress $ip -ErrorAction SilentlyContinue) {{ " +
                $"Set-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate '{provider.DohTemplate}' -AllowFallbackToUdp $true -AutoUpgrade $true " +
                $"}} else {{ " +
                $"Add-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate '{provider.DohTemplate}' -AllowFallbackToUdp $true -AutoUpgrade $true " +
                $"}} }} }}; ";
        }
        else if (provider is null)
        {
            // Otomatiğe dönerken bilinen sağlayıcıların otomatik DoH yükseltmesini kapat (geri alınabilir).
            var allIps = string.Join(",", DnsProviders.All.SelectMany(p => new[] { $"'{p.Primary}'", $"'{p.Secondary}'" }));
            dohPart =
                $"if (Get-Command Set-DnsClientDohServerAddress -ErrorAction SilentlyContinue) {{ " +
                $"foreach ($ip in @({allIps})) {{ " +
                $"Set-DnsClientDohServerAddress -ServerAddress $ip -AutoUpgrade $false -ErrorAction SilentlyContinue " +
                $"}} }}; ";
        }

        return
            "$ErrorActionPreference='Stop'; Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | " +
            $"ForEach-Object {{ Set-DnsClientServerAddress -InterfaceIndex $_.InterfaceIndex {servers} }}; " +
            dohPart +
            "Clear-DnsClientCache; ConvertTo-Json @()";
    }

    private static bool Apply(string? providerId, bool enableDoh)
    {
        var provider = providerId is null ? null : DnsProviders.All.FirstOrDefault(p => p.Id == providerId);
        if (providerId is not null && provider is null)
            return false;
        var script = BuildApplyScript(provider, enableDoh);
        var ok = PowerShellJson.RunAsync(script, NetworkJsonContext.Default.AdapterDtoArray).GetAwaiter().GetResult() is not null;
        Log.Info($"DNS set to {providerId ?? "automatic"} (DoH={enableDoh}): {ok}.");
        return ok;
    }
}
