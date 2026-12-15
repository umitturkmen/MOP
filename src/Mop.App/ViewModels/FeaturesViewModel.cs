using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Features;
using Mop.Core.Localization;
using Mop.Core.Repair;

namespace Mop.App.ViewModels;

/// <summary>Edge kaldırma ve geri yükleme; App katmanı platform sınıflarını buradan çağırır.</summary>
public sealed record EdgeTools(Func<bool> IsInstalled, Func<Task<string>> Remove, Func<Action<string>, Task<bool>> Reinstall);

public sealed partial class FeatureItem : ObservableObject
{
    public FeatureItem(WindowsFeature feature, FeatureState state)
    {
        Feature = feature;
        IsAvailable = state != FeatureState.Unavailable;
        WasOn = state == FeatureState.Enabled;
        IsOn = WasOn;
        Note = !IsAvailable ? Loc.T("features.unavailable") : feature.RecommendOff ? Loc.T("features.recommend_off") : null;
    }

    public WindowsFeature Feature { get; }
    public string Name => Loc.T($"features.{Feature.Id}");
    public string Description => Loc.T($"features.{Feature.Id}.desc");
    public bool IsAvailable { get; }
    public bool WasOn { get; }
    public string? Note { get; }

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    public bool IsChanged => IsAvailable && IsOn != WasOn;
}

/// <summary>WSL, Sandbox, Hyper-V, .NET 3.5 gibi Windows bileşenlerini açıp kapatır (DISM, tek yönetici onayı).</summary>
public sealed partial class FeaturesViewModel : PageViewModel
{
    private readonly IFeatureInventory _inventory;
    private readonly RepairService _repair;

    public FeaturesViewModel(IFeatureInventory inventory, RepairService repair, EdgeTools edge) : base("features", "\uEA86")
    {
        _inventory = inventory;
        _repair = repair;
        _edge = edge;
        EdgeInstalled = edge.IsInstalled();
        _ = LoadAsync();
    }

    private readonly EdgeTools _edge;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveEdgeCommand), nameof(ReinstallEdgeCommand))]
    public partial bool EdgeInstalled { get; private set; }

    /// <summary>"Riskleri okudum" kutusu işaretlenmeden kaldırma düğmesi çalışmaz.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveEdgeCommand))]
    public partial bool EdgeRiskAccepted { get; set; }

    [ObservableProperty]
    public partial string? EdgeStatus { get; private set; }

    private bool CanRemoveEdge() => IsIdle && EdgeInstalled && EdgeRiskAccepted;

    [RelayCommand(CanExecute = nameof(CanRemoveEdge))]
    private async Task RemoveEdgeAsync()
    {
        IsBusy = true;
        EdgeStatus = Loc.T("features.edge.removing");
        try
        {
            var result = await _edge.Remove();
            EdgeInstalled = _edge.IsInstalled();
            EdgeRiskAccepted = false;
            EdgeStatus = Loc.T($"features.edge.result.{result}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanReinstallEdge() => IsIdle && !EdgeInstalled;

    [RelayCommand(CanExecute = nameof(CanReinstallEdge))]
    private async Task ReinstallEdgeAsync()
    {
        IsBusy = true;
        Output.Clear();
        EdgeStatus = Loc.T("features.edge.installing");
        try
        {
            var ok = await _edge.Reinstall(line => Dispatcher.UIThread.Post(() => Output.Add(line)));
            EdgeInstalled = _edge.IsInstalled();
            EdgeStatus = Loc.T(ok && EdgeInstalled ? "features.edge.installed" : "features.edge.install_failed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<FeatureItem> Items { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand), nameof(RemoveEdgeCommand), nameof(ReinstallEdgeCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial int ChangedCount { get; private set; }

    public ObservableCollection<string> Output { get; } = [];

    private async Task LoadAsync()
    {
        IsBusy = true;
        Status = Loc.T("features.loading");
        try
        {
            var states = await _inventory.ReadStatesAsync();
            if (states is null)
            {
                Status = Loc.T("features.read_failed");
                return;
            }
            Items = _inventory.Catalog.Select(f => new FeatureItem(f, f.StateIn(states)))
                .OrderBy(i => !i.IsAvailable)
                .ToList();
            foreach (var item in Items)
                item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(FeatureItem.IsOn)) ChangedCount = Items.Count(i => i.IsChanged); };
            ChangedCount = 0;
            Status = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanApply() => IsIdle && ChangedCount > 0;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        var request = new RepairRequest
        {
            TaskIds = Items.Where(i => i.IsChanged).Select(i => WindowsFeature.TaskId(i.Feature.Id, i.IsOn)).ToList(),
        };
        IsBusy = true;
        Output.Clear();
        Status = Loc.T("features.applying");
        RepairOutcome outcome;
        try
        {
            outcome = await _repair.RunAsync(request, line => Dispatcher.UIThread.Post(() => Output.Add(line)));
        }
        finally
        {
            IsBusy = false;
        }
        await LoadAsync();
        Status = outcome switch
        {
            RepairOutcome.Succeeded => Loc.T("features.done"),
            RepairOutcome.Declined => Loc.T("features.declined"),
            _ => Loc.T("features.failed"),
        };
    }
}
