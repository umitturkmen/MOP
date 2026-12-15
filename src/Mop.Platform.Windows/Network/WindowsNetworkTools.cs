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

    public async Task<bool> SetDnsAsync(string? providerId, CancellationToken cancellationToken = default)
    {
        if (elevation is null || elevation.IsElevated)
            return Apply(providerId);
        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, [providerId ?? "auto"], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Yetkili süreçte: sadece bilinen sağlayıcılardan biri ya da "auto" kabul edilir.</summary>
    public static int ApplyElevated(string providerId) =>
        Apply(providerId == "auto" ? null : providerId) ? ElevatedCommand.Ok : ElevatedCommand.Failed;

    private static bool Apply(string? providerId)
    {
        var provider = providerId is null ? null : DnsProviders.All.FirstOrDefault(p => p.Id == providerId);
        if (providerId is not null && provider is null)
            return false;
        var servers = provider is null ? "-ResetServerAddresses" : $"-ServerAddresses @('{provider.Primary}','{provider.Secondary}')";
        var script =
            "$ErrorActionPreference='Stop'; Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway } | " +
            $"ForEach-Object {{ Set-DnsClientServerAddress -InterfaceIndex $_.InterfaceIndex {servers} }}; Clear-DnsClientCache; ConvertTo-Json @()";
        var ok = PowerShellJson.RunAsync(script, NetworkJsonContext.Default.AdapterDtoArray).GetAwaiter().GetResult() is not null;
        Log.Info($"DNS set to {providerId ?? "automatic"}: {ok}.");
        return ok;
    }
}
