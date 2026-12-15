using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Programs;
using Mop.Core.Safety;

namespace Mop.App.ViewModels;

public sealed partial class AppItem : ObservableObject
{
    private static readonly IBrush MissingTint = new SolidColorBrush(Color.Parse("#2EE06B58"));
    private static readonly IBrush SpecialTint = new SolidColorBrush(Color.Parse("#263DBDB2"));
    private static readonly IBrush CertifiedTint = new SolidColorBrush(Color.Parse("#2449C478"));

    public AppItem(InstalledApp app)
    {
        App = app;
        Safety = SafetyClassifier.ForApp(app);
        SourceText = Loc.T($"programs.source.{app.Source}");
        BloatText = app.Bloat == BloatRating.None ? null : Loc.T($"programs.bloat.{app.Bloat}");
        CertificateText = Loc.T($"programs.bcu.cert.{app.Certificate}");
        SizeText = app.SizeBytes is { } s ? ByteSize.Format(s) : "";
        InstallDateText = app.InstallDate?.ToString("d", ByteSize.Culture) ?? "";
        StartupText = Loc.T(app.RunsAtStartup ? "programs.bcu.yes" : "programs.bcu.no");
        ArchitectureText = app.Architecture ?? "";
        UninstallCommandText = app.UninstallCommand ?? (app.Source == AppSource.Store ? $"Store: {app.Id}" : "");
        AboutUrl = app.AboutUrl ?? "";
        IconGlyph = app.Source switch
        {
            AppSource.Store => "\uE719",
            AppSource.Steam => "\uE7FC",
            AppSource.Scoop or AppSource.Chocolatey or AppSource.Pip or AppSource.Npm => "\uE7B8",
            _ => app.IsUnregistered ? "\uE8B7" : "\uE737",
        };
    }

    public InstalledApp App { get; }
    public string Name => App.Name;
    public string Publisher => App.Publisher ?? "";
    public string Version => App.Version ?? "";
    public string CertificateText { get; }
    public string InstallDateText { get; }
    public string SizeText { get; }
    public string StartupText { get; }
    public string ArchitectureText { get; }
    public string UninstallCommandText { get; }
    public string AboutUrl { get; }
    public string SourceText { get; }
    public string IconGlyph { get; }
    public string? BloatText { get; }
    public bool HasBloat => BloatText is not null;
    public bool IsUnsafe => App.Bloat == BloatRating.Unsafe || Safety.Level == SafetyLevel.Risky;
    public string? BloatNote => App.BloatNote;
    public bool CanReset => App.Source == AppSource.Desktop && !App.IsUnregistered;
    public bool CanOpenFolder => !string.IsNullOrWhiteSpace(App.InstallLocation);

    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    public partial IBrush RowBackground { get; set; } = Brushes.Transparent;

    public void UpdateHighlight(bool hlCertified, bool hlMissing, bool hlSpecial)
    {
        if (hlMissing && (App.HasMissingUninstaller || App.IsUnregistered))
            RowBackground = MissingTint;
        else if (hlSpecial && App.Source != AppSource.Desktop)
            RowBackground = SpecialTint;
        else if (hlCertified && App.Certificate == CertificateStatus.Verified)
            RowBackground = CertifiedTint;
        else
            RowBackground = Brushes.Transparent;
    }
}

public sealed class ProgramListRow
{
    public bool IsGroupHeader { get; init; }
    public string? GroupTitle { get; init; }
    public AppItem? Item { get; init; }
}

public sealed partial class LeftoverRow : ObservableObject
{
    public LeftoverRow(InstalledApp app, Leftover leftover, bool isChecked)
    {
        App = app;
        Leftover = leftover;
        IsChecked = isChecked;
        Safety = SafetyClassifier.ForLeftover(leftover, app);
        KindText = leftover.Kind switch
        {
            LeftoverKind.Folder => Loc.T(leftover.IsRegistry ? "programs.bcu.leftover.kind.Registry" : "programs.bcu.leftover.kind.Folder"),
            _ => Loc.T($"programs.bcu.leftover.kind.{leftover.Kind}"),
        };
    }

    public InstalledApp App { get; }
    public Leftover Leftover { get; }
    public string Display => Leftover.Display;
    public string KindText { get; }
    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public sealed record UpdateItem(AppUpdate Update)
{
    public string Text { get; } = string.Equals(Update.Source, "winget", StringComparison.OrdinalIgnoreCase)
        ? $"{Update.Name}  {Update.Version} → {Update.Available}"
        : $"[{Update.Source}] {Update.Name}  {Update.Version} → {Update.Available}";
}

public sealed partial class ProgramsViewModel : PageViewModel
{
    private readonly IAppInventory _inventory;
    private IReadOnlyList<AppItem> _all = [];
    private bool _pendingQuiet;

    public ProgramsViewModel(IAppInventory inventory) : base("programs", "\uE71D")
    {
        _inventory = inventory;
        SelectedMatchMode = MatchModes[0];
        SelectedTargetProperty = TargetProperties[0];
        _ = RefreshAsync();
    }

    public IReadOnlyList<Choice<SearchMatchMode>> MatchModes { get; } =
        Enum.GetValues<SearchMatchMode>().Select(m => new Choice<SearchMatchMode>(m, Loc.T($"programs.bcu.match.{m}"))).ToList();

    public IReadOnlyList<Choice<SearchTargetProperty>> TargetProperties { get; } =
        Enum.GetValues<SearchTargetProperty>().Select(p => new Choice<SearchTargetProperty>(p, Loc.T($"programs.bcu.target.{p}"))).ToList();

    // --- BCU Sol Panel: Arama ---
    [ObservableProperty] public partial string? Search { get; set; }
    [ObservableProperty] public partial Choice<SearchMatchMode> SelectedMatchMode { get; set; } = null!;
    [ObservableProperty] public partial Choice<SearchTargetProperty> SelectedTargetProperty { get; set; } = null!;
    [ObservableProperty] public partial bool InvertResults { get; set; }

    // --- BCU Sol Panel: Süz (Filtreler) ---
    [ObservableProperty] public partial bool HideMicrosoft { get; set; }
    [ObservableProperty] public partial bool ShowUnregistered { get; set; } = true;
    [ObservableProperty] public partial bool ShowSystemComponents { get; set; }
    [ObservableProperty] public partial bool ShowProtected { get; set; } = true;
    [ObservableProperty] public partial bool ShowUpdates { get; set; }
    [ObservableProperty] public partial bool ShowStoreApps { get; set; } = true;
    [ObservableProperty] public partial bool ShowSteamGames { get; set; } = true;
    [ObservableProperty] public partial bool ShowPackageManagers { get; set; } = true;
    [ObservableProperty] public partial bool OnlyBloatware { get; set; }

    // --- BCU Sol Panel: Liste görünümü ayarları ---
    [ObservableProperty] public partial bool UseCheckboxes { get; set; } = true;
    [ObservableProperty] public partial bool ShowInGroups { get; set; } = true;
    [ObservableProperty] public partial bool HighlightCertified { get; set; } = true;
    [ObservableProperty] public partial bool HighlightMissing { get; set; } = true;
    [ObservableProperty] public partial bool HighlightSpecial { get; set; } = true;

    // --- Sıralama ---
    [ObservableProperty] public partial ProgramSortColumn SortColumn { get; set; } = ProgramSortColumn.Size;
    [ObservableProperty] public partial bool SortDescending { get; set; } = true;

    // --- Liste & Seçim ---
    [ObservableProperty] public partial IReadOnlyList<ProgramListRow> DisplayRows { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<InstalledApp> FilteredApps { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedApp), nameof(HasSelectedApp))]
    public partial ProgramListRow? SelectedRow { get; set; }

    public AppItem? SelectedApp => SelectedRow?.Item;
    public bool HasSelectedApp => SelectedApp is not null;

    [ObservableProperty] public partial bool ShowProperties { get; set; }
    [ObservableProperty] public partial string? HoverSummary { get; set; }
    [ObservableProperty] public partial string TotalSummary { get; private set; } = "";
    [ObservableProperty] public partial string? SelectedSummary { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand), nameof(UninstallCommand), nameof(UninstallQuietCommand), nameof(CheckUpdatesCommand), nameof(UpdateAllCommand), nameof(UpdateOneCommand), nameof(RemoveLeftoversCommand), nameof(ScanLeftoversCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty] public partial string? Status { get; private set; }
    [ObservableProperty] public partial bool IsConfirming { get; private set; }
    [ObservableProperty] public partial string? ConfirmText { get; private set; }

    public ObservableCollection<UpdateItem> Updates { get; } = [];
    public ObservableCollection<LeftoverRow> Leftovers { get; } = [];
    public ObservableCollection<string> Output { get; } = [];

    [ObservableProperty] public partial bool HasLeftovers { get; private set; }
    [ObservableProperty] public partial bool HasUpdates { get; private set; }

    // Filtre veya görünüm değişince otomatik güncelle
    partial void OnSearchChanged(string? value) => ApplyFilter();
    partial void OnSelectedMatchModeChanged(Choice<SearchMatchMode> value) => ApplyFilter();
    partial void OnSelectedTargetPropertyChanged(Choice<SearchTargetProperty> value) => ApplyFilter();
    partial void OnInvertResultsChanged(bool value) => ApplyFilter();
    partial void OnHideMicrosoftChanged(bool value) => ApplyFilter();
    partial void OnShowUnregisteredChanged(bool value) => ApplyFilter();
    partial void OnShowSystemComponentsChanged(bool value) => ApplyFilter();
    partial void OnShowProtectedChanged(bool value) => ApplyFilter();
    partial void OnShowUpdatesChanged(bool value) => ApplyFilter();
    partial void OnShowStoreAppsChanged(bool value) => ApplyFilter();
    partial void OnShowSteamGamesChanged(bool value) => ApplyFilter();
    partial void OnShowPackageManagersChanged(bool value) => ApplyFilter();
    partial void OnOnlyBloatwareChanged(bool value) => ApplyFilter();
    partial void OnShowInGroupsChanged(bool value) => ApplyFilter();
    partial void OnHighlightCertifiedChanged(bool value) => RefreshHighlights();
    partial void OnHighlightMissingChanged(bool value) => RefreshHighlights();
    partial void OnHighlightSpecialChanged(bool value) => RefreshHighlights();

    private void RefreshHighlights()
    {
        foreach (var item in _all)
            item.UpdateHighlight(HighlightCertified, HighlightMissing, HighlightSpecial);
    }

    private void ApplyFilter()
    {
        var opts = new ProgramFilterOptions
        {
            Query = Search,
            MatchMode = SelectedMatchMode?.Value ?? SearchMatchMode.Any,
            TargetProperty = SelectedTargetProperty?.Value ?? SearchTargetProperty.All,
            InvertResults = InvertResults,
            HideMicrosoft = HideMicrosoft,
            ShowUnregistered = ShowUnregistered,
            ShowSystemComponents = ShowSystemComponents,
            ShowProtected = ShowProtected,
            ShowUpdates = ShowUpdates,
            ShowStoreApps = ShowStoreApps,
            ShowSteamGames = ShowSteamGames,
            ShowPackageManagers = ShowPackageManagers,
            OnlyBloatware = OnlyBloatware,
            SortColumn = SortColumn,
            SortDescending = SortDescending,
        };

        var byId = _all.ToDictionary(i => i.App.Id, StringComparer.Ordinal);
        var matchedApps = ProgramFilterEngine.FilterAndSort(_all.Select(i => i.App), opts);
        FilteredApps = matchedApps;

        var rows = new List<ProgramListRow>();
        if (ShowInGroups && SortColumn == ProgramSortColumn.Size)
        {
            SizeGroupBucket? currentBucket = null;
            foreach (var app in matchedApps)
            {
                var bucket = ProgramFilterEngine.BucketOf(app.SizeBytes);
                if (bucket != currentBucket)
                {
                    currentBucket = bucket;
                    rows.Add(new ProgramListRow { IsGroupHeader = true, GroupTitle = Loc.T($"programs.bcu.group.{bucket}") });
                }
                if (byId.TryGetValue(app.Id, out var item))
                    rows.Add(new ProgramListRow { Item = item });
            }
        }
        else
        {
            foreach (var app in matchedApps)
            {
                if (byId.TryGetValue(app.Id, out var item))
                    rows.Add(new ProgramListRow { Item = item });
            }
        }

        DisplayRows = rows;
        var totalSize = matchedApps.Sum(a => a.SizeBytes ?? 0);
        TotalSummary = Loc.T("programs.bcu.summary", ByteSize.Count(matchedApps.Count), ByteSize.Format(totalSize));
        UpdateSelectionSummary();
    }

    private void UpdateSelectionSummary()
    {
        var checkedItems = _all.Where(i => i.IsChecked).ToList();
        SelectedSummary = checkedItems.Count > 0
            ? Loc.T("programs.bcu.selected_count", ByteSize.Count(checkedItems.Count), ByteSize.Format(checkedItems.Sum(i => i.App.SizeBytes ?? 0)))
            : null;
    }

    [RelayCommand]
    private void SortBy(string columnName)
    {
        if (!Enum.TryParse<ProgramSortColumn>(columnName, out var col))
            return;
        if (SortColumn == col)
            SortDescending = !SortDescending;
        else
        {
            SortColumn = col;
            SortDescending = col is ProgramSortColumn.Size or ProgramSortColumn.InstallDate;
        }
        ApplyFilter();
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var row in DisplayRows)
        {
            if (row.Item is { } item)
                item.IsChecked = true;
        }
        UpdateSelectionSummary();
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var item in _all)
            item.IsChecked = false;
        UpdateSelectionSummary();
    }

    [RelayCommand]
    private void InvertSelection()
    {
        foreach (var row in DisplayRows)
        {
            if (row.Item is { } item)
                item.IsChecked = !item.IsChecked;
        }
        UpdateSelectionSummary();
    }

    [RelayCommand]
    private void ToggleProperties() => ShowProperties = !ShowProperties;

    public void SelectByApp(InstalledApp app)
    {
        var row = DisplayRows.FirstOrDefault(r => r.Item?.App.Id == app.Id);
        if (row is not null)
            SelectedRow = row;
    }

    [RelayCommand]
    private void OpenInstallFolder(AppItem? item)
    {
        var target = item ?? SelectedApp;
        if (target?.App.InstallLocation is { Length: > 0 } loc)
            Services.Files.Reveal(loc);
    }

    [RelayCommand]
    private void ResetApp(AppItem? item)
    {
        var target = item ?? SelectedApp;
        if (target is null)
            return;
        var count = _inventory.ResetAppData(target.App);
        Status = count > 0
            ? Loc.T("programs.reset.done", target.Name, ByteSize.Count(count))
            : Loc.T("programs.reset.none", target.Name);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ScanLeftoversAsync(AppItem? item)
    {
        var targets = item is not null
            ? [item]
            : GetTargetApps();
        if (targets.Count == 0)
        {
            Status = Loc.T("programs.none.selected");
            return;
        }

        IsBusy = true;
        Leftovers.Clear();
        try
        {
            foreach (var target in targets)
            {
                var found = await Task.Run(() => _inventory.FindLeftovers(target.App));
                foreach (var leftover in found)
                {
                    var safety = SafetyClassifier.ForLeftover(leftover, target.App);
                    Leftovers.Add(new LeftoverRow(target.App, leftover, isChecked: safety.Level == SafetyLevel.Safe));
                }
            }
            HasLeftovers = Leftovers.Count > 0;
            Status = Leftovers.Count == 0
                ? Loc.T("programs.bcu.leftover.none", targets[0].Name)
                : Loc.T("programs.bcu.leftover.found", targets.Count == 1 ? targets[0].Name : ByteSize.Count(targets.Count), ByteSize.Count(Leftovers.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SelectSafeLeftovers()
    {
        foreach (var l in Leftovers)
            l.IsChecked = l.SafetyLevel == SafetyLevel.Safe;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        Status = Loc.T("programs.loading");
        try
        {
            var apps = await _inventory.ListAsync();
            var list = apps.Select(a =>
            {
                var item = new AppItem(a);
                item.UpdateHighlight(HighlightCertified, HighlightMissing, HighlightSpecial);
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(AppItem.IsChecked))
                        UpdateSelectionSummary();
                };
                return item;
            }).ToList();
            _all = list;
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

    private List<AppItem> GetTargetApps()
    {
        var checkedItems = _all.Where(i => i.IsChecked).ToList();
        if (checkedItems.Count > 0)
            return checkedItems;
        return SelectedApp is { } sel ? [sel] : [];
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Uninstall() => BeginUninstall(quiet: false);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void UninstallQuiet() => BeginUninstall(quiet: true);

    private void BeginUninstall(bool quiet)
    {
        var selected = GetTargetApps();
        if (selected.Count == 0)
        {
            Status = Loc.T("programs.none.selected");
            return;
        }
        _pendingQuiet = quiet;
        ConfirmText = selected.Any(i => i.IsUnsafe)
            ? Loc.T("programs.confirm.unsafe", ByteSize.Count(selected.Count))
            : Loc.T("programs.confirm", ByteSize.Count(selected.Count));
        IsConfirming = true;
    }

    [RelayCommand]
    private void CancelUninstall() => IsConfirming = false;

    /// <summary>Seçilenleri sırayla kaldırır; ardından BCU tarzı derin artık taraması yapar.</summary>
    [RelayCommand]
    private async Task ConfirmUninstallAsync()
    {
        IsConfirming = false;
        IsBusy = true;
        Leftovers.Clear();
        var selected = GetTargetApps();
        var removed = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                var app = selected[i].App;
                Status = Loc.T("programs.uninstalling", app.Name, i + 1, selected.Count);
                if (!await _inventory.UninstallAsync(app, quiet: _pendingQuiet))
                    continue;
                removed++;
                foreach (var leftover in await Task.Run(() => _inventory.FindLeftovers(app)))
                {
                    var safety = SafetyClassifier.ForLeftover(leftover, app);
                    var shouldCheck = safety.Level == SafetyLevel.Safe
                        || (leftover.Kind == LeftoverKind.Folder && leftover.Path.Equals(app.InstallLocation, StringComparison.OrdinalIgnoreCase));
                    Leftovers.Add(new LeftoverRow(app, leftover, shouldCheck));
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
        var chosen = Leftovers.Where(l => l.IsChecked).ToList();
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
