using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Safety;
using Mop.Core.Tweaks;

namespace Mop.App.ViewModels;

public sealed partial class TweakSetting : ObservableObject
{
    private readonly PrivacyViewModel _owner;

    public TweakSetting(TweakDefinition definition, PrivacyViewModel owner)
    {
        Definition = definition;
        _owner = owner;
        Safety = SafetyClassifier.ForTweak(definition);
    }

    public TweakDefinition Definition { get; }
    public string Label => Definition.Label;
    public string? Description => Definition.Description;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool Recommended => Definition.Recommended;
    public bool RequiresAdmin => Definition.RequiresAdmin;
    public bool RequiresReboot => Definition.RequiresReboot;
    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    /// <summary>Şu anki durum (null: okunamadı).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText), nameof(HasState), nameof(IsPending))]
    public partial bool? Applied { get; set; }

    public bool HasState => Applied != false;

    /// <summary>Kullanıcının istediği durum (anahtar).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    public partial bool Desired { get; set; }

    public bool IsPending => Desired != (Applied == true);

    public string StateText => Applied switch
    {
        true => Loc.T("privacy.state.applied"),
        false => "",
        null => Loc.T("privacy.state.unknown"),
    };

    partial void OnDesiredChanged(bool value) => _owner.RefreshPending();
}

public sealed class TweakGroup(string title, IReadOnlyList<TweakSetting> items)
{
    public string Title { get; } = title;
    public IReadOnlyList<TweakSetting> Items { get; } = items;
}

public sealed partial class PrivacyViewModel : PageViewModel
{
    private readonly Func<Mop.Core.Tweaks.TweakService> _service;
    private readonly Func<IReadOnlyList<(string Id, string Label)>> _categories;
    private readonly Task _loading;

    public PrivacyViewModel(Func<Mop.Core.Tweaks.TweakService> service, Func<IReadOnlyList<(string Id, string Label)>> categories) : base("privacy", "\uE72E")
    {
        _service = service;
        _categories = categories;
        _loading = LoadAsync();
    }

    [ObservableProperty]
    public partial IReadOnlyList<TweakGroup> Groups { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ApplyChangesCommand), nameof(SelectRecommendedCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyChangesCommand))]
    public partial int PendingCount { get; private set; }

    [ObservableProperty]
    public partial bool ShowRestartExplorer { get; private set; }

    public string ApplyText => Loc.T("privacy.apply", ByteSize.Count(PendingCount));

    partial void OnPendingCountChanged(int value) => OnPropertyChanged(nameof(ApplyText));

    private IEnumerable<TweakSetting> All => Groups.SelectMany(g => g.Items);

    internal void RefreshPending() => PendingCount = All.Count(i => i.IsPending);

    public async Task<IReadOnlyList<string>> GetDesiredTweakIdsAsync()
    {
        await _loading;
        return All.Where(i => i.Desired).Select(i => i.Definition.Id).ToList();
    }

    public async Task<int> ApplyTweakSelectionAsync(IReadOnlyCollection<string> ids)
    {
        await _loading;
        var set = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        var matched = 0;
        foreach (var item in All)
        {
            var isMatch = set.Contains(item.Definition.Id);
            item.Desired = isMatch;
            if (isMatch)
                matched++;
        }
        RefreshPending();
        return matched;
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        Status = Loc.T("privacy.loading");
        try
        {
            var (service, categories) = await Task.Run(() => (_service(), _categories()));
            var items = service.Tweaks.Select(t => new TweakSetting(t, this)).ToList();
            await Task.Run(() =>
            {
                foreach (var item in items)
                    item.Applied = service.IsApplied(item.Definition);
            });
            foreach (var item in items)
                item.Desired = item.Applied == true;
            Groups = categories
                .Select(c => new TweakGroup(c.Label, items.Where(i => i.Definition.Category == c.Id).OrderBy(i => i.Definition.Priority).ToList()))
                .Where(g => g.Items.Count > 0)
                .ToList();
            RefreshPending();
            var applied = items.Count(i => i.Applied == true);
            Status = Loc.T("privacy.count", ByteSize.Count(applied), ByteSize.Count(items.Count));
        }
        catch (Exception ex)
        {
            Log.Error("Loading tweaks failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void SelectRecommended()
    {
        foreach (var item in All.Where(i => i.Recommended))
            item.Desired = true;
    }

    private bool CanApply() => IsIdle && PendingCount > 0;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyChangesAsync()
    {
        var pending = All.Where(i => i.IsPending).ToList();
        var request = new TweakRequest
        {
            Apply = pending.Where(i => i.Desired).Select(i => i.Definition.Id).ToList(),
            Revert = pending.Where(i => !i.Desired).Select(i => i.Definition.Id).ToList(),
        };
        IsBusy = true;
        Status = Loc.T("privacy.applying");
        try
        {
            var outcome = await _service().RunAsync(request);
            foreach (var item in pending)
                item.Applied = _service().IsApplied(item.Definition);
            // Uygulanamayanlar eski haline döner ki ekran gerçeği göstersin.
            foreach (var item in pending.Where(i => i.Applied is { } a && a != i.Desired))
                item.Desired = item.Applied == true;
            Status = outcome switch
            {
                TweakOutcome.Succeeded => Loc.T("privacy.done", ByteSize.Count(pending.Count))
                    + (pending.Any(p => p.RequiresReboot) ? " " + Loc.T("repair.done.restart") : " " + Loc.T("privacy.done.explorer")),
                TweakOutcome.Declined => Loc.T("privacy.declined"),
                _ => Loc.T("privacy.failed"),
            };
            ShowRestartExplorer = outcome == TweakOutcome.Succeeded;
            RefreshPending();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RestartExplorer()
    {
        Services.RestartExplorer();
        ShowRestartExplorer = false;
    }
}
