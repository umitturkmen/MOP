using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Programs;

namespace Mop.App.ViewModels;

public sealed partial class AppItem(InstalledApp app) : ObservableObject
{
    public InstalledApp App { get; } = app;
    public string Name => App.Name;
    public string Details { get; } = string.Join("   ", new[]
    {
        app.Publisher,
        app.Version,
        app.SizeBytes is { } size ? ByteSize.Format(size) : null,
        app.InstallDate?.ToString("d", ByteSize.Culture),
    }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string SourceText { get; } = Loc.T($"programs.source.{app.Source}");
    public string? BloatText { get; } = app.Bloat == BloatRating.None ? null : Loc.T($"programs.bloat.{app.Bloat}");
    public bool HasBloat => BloatText is not null;
    public bool IsUnsafe => App.Bloat == BloatRating.Unsafe;
    public string? BloatNote => App.BloatNote;
    public bool CanReset => App.Source == AppSource.Desktop;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public sealed record UpdateItem(AppUpdate Update)
{
    public string Text { get; } = string.Equals(Update.Source, "winget", StringComparison.OrdinalIgnoreCase)
        ? $"{Update.Name}  {Update.Version} → {Update.Available}"
        : $"[{Update.Source}] {Update.Name}  {Update.Version} → {Update.Available}";
}

public enum ProgramFilter
{
    All,
    Large,
    Desktop,
    Store,
    Steam,
    Packages,
    Preinstalled,
}

public enum ProgramSort
{
    Name,
    Size,
    Date,
}

public sealed partial class ProgramsViewModel : PageViewModel
{
    private readonly IAppInventory _inventory;
    private IReadOnlyList<AppItem> _all = [];

    public ProgramsViewModel(IAppInventory inventory) : base("programs", "\uE71D")
    {
        _inventory = inventory;
        SelectedFilter = Filters[0];
        SelectedSort = Sorts[0];
        _ = RefreshAsync();
    }

    public IReadOnlyList<Choice<ProgramFilter>> Filters { get; } =
        Enum.GetValues<ProgramFilter>().Select(f => new Choice<ProgramFilter>(f, Loc.T($"programs.filter.{f}"))).ToList();

    public IReadOnlyList<Choice<ProgramSort>> Sorts { get; } =
        Enum.GetValues<ProgramSort>().Select(s => new Choice<ProgramSort>(s, Loc.T($"programs.sort.{s}"))).ToList();

    [ObservableProperty]
    public partial Choice<ProgramFilter> SelectedFilter { get; set; } = null!;

    [ObservableProperty]
    public partial Choice<ProgramSort> SelectedSort { get; set; } = null!;

    [ObservableProperty]
    public partial string? Search { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<AppItem> Items { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand), nameof(UninstallCommand), nameof(CheckUpdatesCommand), nameof(UpdateAllCommand), nameof(UpdateOneCommand), nameof(RemoveLeftoversCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    public partial string? ConfirmText { get; private set; }

    public ObservableCollection<UpdateItem> Updates { get; } = [];
    public ObservableCollection<SelectablePath> Leftovers { get; } = [];

    /// <summary>Listedeki her satırın hangi programa ait hangi artık olduğu.</summary>
    private readonly Dictionary<SelectablePath, (InstalledApp App, Leftover Leftover)> _leftovers = [];
    public ObservableCollection<string> Output { get; } = [];

    [ObservableProperty]
    public partial bool HasLeftovers { get; private set; }

    [ObservableProperty]
    public partial bool HasUpdates { get; private set; }

    partial void OnSearchChanged(string? value) => ApplyFilter();

    partial void OnSelectedFilterChanged(Choice<ProgramFilter> value) => ApplyFilter();

    partial void OnSelectedSortChanged(Choice<ProgramSort> value) => ApplyFilter();

    private void ApplyFilter()
    {
        const long largeThreshold = 500L * 1024 * 1024;
        var filter = SelectedFilter?.Value ?? ProgramFilter.All;
        var query = _all.Where(i => filter switch
            {
                ProgramFilter.Large => (i.App.SizeBytes ?? 0) >= largeThreshold,
                ProgramFilter.Desktop => i.App.Source == AppSource.Desktop,
                ProgramFilter.Store => i.App.Source == AppSource.Store,
                ProgramFilter.Steam => i.App.Source == AppSource.Steam,
                ProgramFilter.Packages => i.App.Source is AppSource.Scoop or AppSource.Chocolatey or AppSource.Pip or AppSource.Npm,
                ProgramFilter.Preinstalled => i.App.Bloat != BloatRating.None,
                _ => true,
            })
            .Where(i => string.IsNullOrWhiteSpace(Search)
                || i.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
                || (i.App.Publisher?.Contains(Search, StringComparison.CurrentCultureIgnoreCase) ?? false));

        var sort = SelectedSort?.Value ?? ProgramSort.Name;
        Items = (sort switch
        {
            ProgramSort.Size => query.OrderByDescending(i => i.App.SizeBytes ?? 0).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
            ProgramSort.Date => query.OrderByDescending(i => i.App.InstallDate ?? DateOnly.MinValue).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => query.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase),
        }).ToList();
    }

    [RelayCommand]
    private void ResetApp(AppItem item)
    {
        var count = _inventory.ResetAppData(item.App);
        Status = count > 0
            ? Loc.T("programs.reset.done", item.Name, ByteSize.Count(count))
            : Loc.T("programs.reset.none", item.Name);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        Status = Loc.T("programs.loading");
        try
        {
            var apps = await _inventory.ListAsync();
            _all = apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).Select(a => new AppItem(a)).ToList();
            SelectedFilter ??= Filters[0];
            ApplyFilter();
            Status = Loc.T("programs.count", ByteSize.Count(_all.Count));
        }
        catch (Exception ex)
        {
            Log.Error("Listing programs failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Uninstall()
    {
        var selected = _all.Where(i => i.IsChecked).ToList();
        if (selected.Count == 0)
        {
            Status = Loc.T("programs.none.selected");
            return;
        }
        ConfirmText = selected.Any(i => i.IsUnsafe)
            ? Loc.T("programs.confirm.unsafe", ByteSize.Count(selected.Count))
            : Loc.T("programs.confirm", ByteSize.Count(selected.Count));
        IsConfirming = true;
    }

    [RelayCommand]
    private void CancelUninstall() => IsConfirming = false;

    /// <summary>Seçilenleri sırayla kaldırır; sonra her birinin artıklarını listeler.</summary>
    [RelayCommand]
    private async Task ConfirmUninstallAsync()
    {
        IsConfirming = false;
        IsBusy = true;
        Leftovers.Clear();
        _leftovers.Clear();
        var selected = _all.Where(i => i.IsChecked).ToList();
        var removed = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                var app = selected[i].App;
                Status = Loc.T("programs.uninstalling", app.Name, i + 1, selected.Count);
                if (!await _inventory.UninstallAsync(app, quiet: true))
                    continue;
                removed++;
                foreach (var leftover in await Task.Run(() => _inventory.FindLeftovers(app)))
                {
                    // Programın kendi klasörü ve hedefi kalmamış kayıtlar seçili gelir.
                    var row = new SelectablePath(leftover.Display,
                        isChecked: leftover.Kind != LeftoverKind.Folder || leftover.Path.Equals(app.InstallLocation, StringComparison.OrdinalIgnoreCase));
                    _leftovers[row] = (app, leftover);
                    Leftovers.Add(row);
                }
            }
            HasLeftovers = Leftovers.Count > 0;
            Status = Loc.T("programs.uninstalled", ByteSize.Count(removed), ByteSize.Count(selected.Count));
        }
        finally
        {
            IsBusy = false;
        }
        var status = Status;
        await RefreshAsync();
        Status = status;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RemoveLeftoversAsync()
    {
        var chosen = Leftovers.Where(l => l.IsChecked).Select(l => _leftovers[l]).ToList();
        if (chosen.Count == 0)
            return;
        IsBusy = true;
        try
        {
            var ok = true;
            foreach (var group in chosen.GroupBy(c => c.App))
                ok &= await _inventory.RemoveLeftoversAsync(group.Key, group.Select(c => c.Leftover).ToList());
            Status = ok ? Loc.T("programs.leftovers.removed", ByteSize.Count(chosen.Count)) : Loc.T("programs.leftovers.failed");
            Leftovers.Clear();
            _leftovers.Clear();
            HasLeftovers = false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task CheckUpdatesAsync()
    {
        IsBusy = true;
        Status = Loc.T("programs.updates.checking");
        try
        {
            var updates = await _inventory.ListUpdatesAsync();
            Updates.Clear();
            foreach (var update in updates ?? [])
                Updates.Add(new UpdateItem(update));
            HasUpdates = Updates.Count > 0;
            Status = updates is null ? Loc.T("programs.updates.unavailable")
                : Updates.Count == 0 ? Loc.T("programs.updates.none")
                : Loc.T("programs.updates.found", ByteSize.Count(Updates.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task UpdateOneAsync(UpdateItem item) => UpgradeAsync(item.Update, item.Update.Name);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task UpdateAllAsync() => UpgradeAsync(null, Loc.T("programs.updates.all"));

    private async Task UpgradeAsync(AppUpdate? update, string title)
    {
        IsBusy = true;
        Output.Clear();
        Status = Loc.T("programs.updating", title);
        try
        {
            void Append(string line) => Dispatcher.UIThread.Post(() => Output.Add(line));
            bool ok;
            if (update is not null)
            {
                ok = await _inventory.UpgradeAsync(update, Append);
            }
            else
            {
                ok = await _inventory.UpgradeAsync((string?)null, Append);
                foreach (var extra in Updates.Select(u => u.Update).Where(u => !string.Equals(u.Source, "winget", StringComparison.OrdinalIgnoreCase)).ToList())
                    ok &= await _inventory.UpgradeAsync(extra, Append);
            }
            Status = ok ? Loc.T("programs.updated", title) : Loc.T("programs.update.failed", title);
        }
        finally
        {
            IsBusy = false;
        }
        await CheckUpdatesAsync();
    }
}
