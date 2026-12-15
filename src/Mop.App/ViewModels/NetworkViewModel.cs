using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Network;

namespace Mop.App.ViewModels;

public sealed partial class HostsRow : ObservableObject
{
    public HostsRow(HostsEntry entry)
    {
        Ip = entry.Ip;
        Hostname = entry.Hostname;
        Comment = entry.Comment;
        IsEnabled = entry.IsEnabled;
    }

    public string Ip { get; }
    public string Hostname { get; }
    public string? Comment { get; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    public HostsEntry ToEntry() => new(Ip, Hostname, Comment, IsEnabled);
}

public sealed partial class DnsChoice(DnsProvider provider) : ObservableObject
{
    public DnsProvider Provider { get; } = provider;
    public string Name => Provider.Name;
    public string Servers => $"{Provider.Primary}   {Provider.Secondary}";
    public string? Note { get; } = Loc.TryT($"network.dns.{provider.Id}");

    [ObservableProperty]
    public partial string? Latency { get; set; }

    [ObservableProperty]
    public partial bool IsFastest { get; set; }

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}

public sealed partial class NetworkViewModel : PageViewModel
{
    private readonly INetworkTools _tools;
    private readonly IHostsEditor _hosts;
    private readonly IAppFirewall _firewall;

    public NetworkViewModel(INetworkTools tools, IHostsEditor hosts, IAppFirewall firewall) : base("network", "\uE968")
    {
        _tools = tools;
        _hosts = hosts;
        _firewall = firewall;
        Providers = DnsProviders.All.Select(p => new DnsChoice(p)).ToList();
        ReloadHosts();
        _ = RefreshAsync();
        _ = RefreshFirewallAsync();
    }

    public bool SupportsDoh => _tools.SupportsDoh;

    [ObservableProperty]
    public partial bool EnableDoh { get; set; } = true;

    public IReadOnlyList<DnsChoice> Providers { get; }

    [ObservableProperty]
    public partial IReadOnlyList<InfoRow> Current { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(UseCommand), nameof(UseAutomaticCommand), nameof(MeasureCommand), nameof(PingCommand), nameof(SaveHostsCommand), nameof(ToggleTelemetryBlockCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial string? PingHost { get; set; } = "google.com";

    [ObservableProperty]
    public partial string? PingResult { get; private set; }

    private async Task RefreshAsync()
    {
        var adapters = await _tools.GetDnsAsync();
        Current = adapters is null
            ? [new InfoRow(Loc.T("network.current"), Loc.T("network.unreadable"))]
            : adapters.Select(a => new InfoRow(a.Adapter, a.Servers.Count == 0 ? Loc.T("network.automatic") : string.Join("   ", a.Servers))).ToList();
        var servers = adapters?.SelectMany(a => a.Servers).ToHashSet() ?? [];
        foreach (var provider in Providers)
            provider.IsCurrent = servers.Contains(provider.Provider.Primary);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task MeasureAsync()
    {
        IsBusy = true;
        Status = Loc.T("network.measuring");
        try
        {
            var results = await Task.WhenAll(Providers.Select(async p => (Choice: p, Ms: await _tools.PingAsync(p.Provider.Primary))));
            foreach (var (choice, ms) in results)
            {
                choice.Latency = ms is { } value ? $"{value:N0} ms" : Loc.T("network.noanswer");
                choice.IsFastest = false;
            }
            if (results.Where(r => r.Ms is not null).OrderBy(r => r.Ms).FirstOrDefault() is { Choice: { } fastest })
                fastest.IsFastest = true;
            Status = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task UseAsync(DnsChoice choice) => SetAsync(choice.Provider.Id, choice.Name);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task UseAutomaticAsync() => SetAsync(null, Loc.T("network.automatic"));

    private async Task SetAsync(string? id, string name)
    {
        IsBusy = true;
        try
        {
            var useDoh = id is not null && SupportsDoh && EnableDoh;
            var ok = await _tools.SetDnsAsync(id, useDoh);
            Status = ok
                ? (useDoh ? Loc.T("network.dns.set.doh", name) : Loc.T("network.dns.set", name))
                : Loc.T("network.dns.failed");
            await RefreshAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task PingAsync()
    {
        if (string.IsNullOrWhiteSpace(PingHost))
            return;
        IsBusy = true;
        PingResult = Loc.T("network.pinging");
        try
        {
            var ms = await _tools.PingAsync(PingHost.Trim());
            PingResult = ms is { } value ? Loc.T("network.ping.result", value.ToString("N0", ByteSize.Culture)) : Loc.T("network.noanswer");
        }
        catch (Exception ex) when (ex is ArgumentException or System.Net.NetworkInformation.PingException)
        {
            PingResult = Loc.T("network.noanswer");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- hosts dosyası düzenleyici ---

    public ObservableCollection<HostsRow> HostsEntries { get; } = [];

    [ObservableProperty]
    public partial string NewHostIp { get; set; } = "127.0.0.1";

    [ObservableProperty]
    public partial string NewHostName { get; set; } = "";

    [ObservableProperty]
    public partial string NewHostComment { get; set; } = "";

    [ObservableProperty]
    public partial string? HostsStatus { get; private set; }

    [ObservableProperty]
    public partial bool HasNoHostsEntries { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TelemetryButtonText))]
    public partial bool TelemetryBlocked { get; private set; }

    public string TelemetryDescription { get; } = Loc.T("network.telemetry.desc", ByteSize.Count(TelemetryHosts.Domains.Count));

    public string TelemetryButtonText => TelemetryBlocked ? Loc.T("network.telemetry.disable") : Loc.T("network.telemetry.enable");

    [RelayCommand]
    private void ReloadHosts()
    {
        HostsEntries.Clear();
        var loaded = _hosts.Load();
        foreach (var entry in loaded)
            HostsEntries.Add(new HostsRow(entry));
        HasNoHostsEntries = HostsEntries.Count == 0;
        TelemetryBlocked = TelemetryHosts.IsApplied(loaded);
        HostsStatus = null;
    }

    [RelayCommand]
    private void AddHostEntry()
    {
        if (!HostsFile.IsValid(NewHostIp, NewHostName))
        {
            HostsStatus = Loc.T("network.hosts.invalid");
            return;
        }
        var comment = string.IsNullOrWhiteSpace(NewHostComment) ? null : NewHostComment.Trim();
        HostsEntries.Add(new HostsRow(new HostsEntry(NewHostIp.Trim(), NewHostName.Trim(), comment, IsEnabled: true)));
        HasNoHostsEntries = false;
        NewHostName = "";
        NewHostComment = "";
        HostsStatus = null;
    }

    [RelayCommand]
    private void RemoveHostEntry(HostsRow row)
    {
        HostsEntries.Remove(row);
        HasNoHostsEntries = HostsEntries.Count == 0;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveHostsAsync()
    {
        IsBusy = true;
        HostsStatus = null;
        try
        {
            var entries = HostsEntries.Select(r => r.ToEntry()).ToList();
            var ok = await _hosts.SaveAsync(entries);
            HostsStatus = ok ? Loc.T("network.hosts.saved") : Loc.T("network.hosts.failed");
            if (ok)
                TelemetryBlocked = TelemetryHosts.IsApplied(entries);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ToggleTelemetryBlockAsync()
    {
        IsBusy = true;
        HostsStatus = null;
        try
        {
            var current = _hosts.Load();
            var enabling = !TelemetryHosts.IsApplied(current);
            var updated = enabling ? TelemetryHosts.Apply(current) : TelemetryHosts.Remove(current);
            var ok = await _hosts.SaveAsync(updated);
            if (ok)
            {
                ReloadHosts();
                HostsStatus = enabling
                    ? Loc.T("network.telemetry.enabled", ByteSize.Count(TelemetryHosts.Domains.Count))
                    : Loc.T("network.telemetry.disabled");
            }
            else
            {
                HostsStatus = Loc.T("network.hosts.failed");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- Uygulama bazlı güvenlik duvarı (Firewall) ---

    public ObservableCollection<FirewallRuleInfo> BlockedApps { get; } = [];

    [ObservableProperty]
    public partial bool HasNoBlockedApps { get; private set; } = true;

    [ObservableProperty]
    public partial string? FirewallStatus { get; private set; }

    private async Task RefreshFirewallAsync()
    {
        var rules = await _firewall.ListBlockedAsync();
        BlockedApps.Clear();
        foreach (var rule in rules)
            BlockedApps.Add(rule);
        HasNoBlockedApps = BlockedApps.Count == 0;
    }

    public async Task BlockAppAsync(string exePath)
    {
        IsBusy = true;
        FirewallStatus = null;
        try
        {
            var ok = await _firewall.BlockAppAsync(exePath);
            FirewallStatus = ok ? Loc.T("network.fw.blocked", Path.GetFileName(exePath)) : Loc.T("network.fw.failed");
            if (ok)
                await RefreshFirewallAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UnblockAppAsync(FirewallRuleInfo rule)
    {
        IsBusy = true;
        FirewallStatus = null;
        try
        {
            var ok = await _firewall.UnblockAppAsync(rule.RuleName);
            FirewallStatus = ok ? Loc.T("network.fw.unblocked") : Loc.T("network.fw.failed");
            if (ok)
                await RefreshFirewallAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }
}
