using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Network;

namespace Mop.App.ViewModels;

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

    public NetworkViewModel(INetworkTools tools) : base("network", "\uE968")
    {
        _tools = tools;
        Providers = DnsProviders.All.Select(p => new DnsChoice(p)).ToList();
        _ = RefreshAsync();
    }

    public IReadOnlyList<DnsChoice> Providers { get; }

    [ObservableProperty]
    public partial IReadOnlyList<InfoRow> Current { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(UseCommand), nameof(UseAutomaticCommand), nameof(MeasureCommand), nameof(PingCommand))]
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
            Status = await _tools.SetDnsAsync(id) ? Loc.T("network.dns.set", name) : Loc.T("network.dns.failed");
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
}
