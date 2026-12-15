using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Programs;

namespace Mop.App.ViewModels;

public sealed partial class CatalogItem(CatalogApp app) : ObservableObject
{
    public CatalogApp App { get; } = app;
    public string Name => App.Name;
    public string? Description => App.Description;
    public string CategoryText { get; } = Loc.TryT($"install.cat.{app.Category}") ?? app.Category;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    public partial bool IsInstalled { get; set; }
}

/// <summary>winutil'in kataloğundan seçilen uygulamaları winget ile sırayla, sessizce kurar.</summary>
public sealed partial class InstallViewModel : PageViewModel
{
    private readonly IAppInventory _inventory;
    private readonly List<CatalogItem> _all;
    private IReadOnlySet<string>? _installedIds;

    public InstallViewModel(IAppInventory inventory, IReadOnlyList<CatalogApp> catalog) : base("install", "\uE896")
    {
        _inventory = inventory;
        _all = catalog.Select(a => new CatalogItem(a)).ToList();
        Categories = [new Choice<string>("", Loc.T("install.cat.all")), .. catalog.Select(a => a.Category).Distinct().Order()
            .Select(c => new Choice<string>(c, Loc.TryT($"install.cat.{c}") ?? c))];
        SelectedCategory = Categories[0];
        foreach (var item in _all)
            item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CatalogItem.IsChecked)) UpdateSelection(); };
        _ = MarkInstalledAsync();
    }

    public IReadOnlyList<Choice<string>> Categories { get; }

    [ObservableProperty]
    public partial Choice<string> SelectedCategory { get; set; }

    [ObservableProperty]
    public partial string? Search { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CatalogItem> Items { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(SearchWingetCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    public partial int SelectedCount { get; private set; }

    public string InstallText => Loc.T("install.run", ByteSize.Count(SelectedCount));

    public ObservableCollection<string> Output { get; } = [];

    partial void OnSelectedCountChanged(int value) => OnPropertyChanged(nameof(InstallText));

    partial void OnSearchChanged(string? value) => Filter();

    partial void OnSelectedCategoryChanged(Choice<string> value) => Filter();

    private void UpdateSelection() => SelectedCount = _all.Count(i => i.IsChecked);

    private void Filter() => Items = _all
        .Where(i => SelectedCategory is null || SelectedCategory.Value.Length == 0 || i.App.Category == SelectedCategory.Value)
        .Where(i => string.IsNullOrWhiteSpace(Search) || i.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
            || (i.Description?.Contains(Search, StringComparison.CurrentCultureIgnoreCase) ?? false))
        .ToList();

    private async Task MarkInstalledAsync()
    {
        Status = Loc.T("install.checking");
        _installedIds = await _inventory.ListInstalledIdsAsync();
        foreach (var item in _all)
            item.IsInstalled = _installedIds?.Contains(item.App.WingetId) == true;
        Status = _installedIds is null ? Loc.T("programs.updates.unavailable") : null;
    }

    private CatalogItem AddOrGetItem(string name, string wingetId, string? description = null)
    {
        var existing = _all.FirstOrDefault(i => string.Equals(i.App.WingetId, wingetId, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
            return existing;
        var item = new CatalogItem(new CatalogApp(wingetId, name, "winget", description ?? wingetId, wingetId, false, null))
        {
            IsInstalled = _installedIds?.Contains(wingetId) == true,
        };
        item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(CatalogItem.IsChecked)) UpdateSelection(); };
        _all.Add(item);
        return item;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SearchWingetAsync()
    {
        if (string.IsNullOrWhiteSpace(Search) || Search.Trim().Length < 2)
            return;
        IsBusy = true;
        Status = Loc.T("install.winget.searching");
        try
        {
            var found = await _inventory.SearchWingetAsync(Search.Trim());
            if (found is null)
            {
                Status = Loc.T("programs.updates.unavailable");
                return;
            }
            var shown = new List<CatalogItem>();
            foreach (var res in found)
                shown.Add(AddOrGetItem(res.Name, res.Id, $"{res.Id}  ({res.Version})"));
            Items = shown;
            Status = found.Count == 0
                ? Loc.T("install.winget.none")
                : Loc.T("install.winget.found", ByteSize.Count(found.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<string> ExportBundleJsonAsync()
    {
        var selected = _all.Where(i => i.IsChecked).Select(i => i.App.WingetId).ToList();
        IEnumerable<string> ids = selected.Count > 0
            ? selected
            : (_installedIds ?? await _inventory.ListInstalledIdsAsync() ?? (IReadOnlySet<string>)new HashSet<string>());
        var idList = ids.ToList();
        Status = Loc.T("install.bundle.exported", ByteSize.Count(idList.Count));
        return AppBundle.Serialize(idList);
    }

    public void ImportBundleJson(string json)
    {
        var ids = AppBundle.Deserialize(json);
        if (ids is null || ids.Count == 0)
        {
            Status = Loc.T("install.bundle.invalid");
            return;
        }
        foreach (var id in ids)
        {
            var item = AddOrGetItem(id, id, id);
            item.IsChecked = true;
        }
        SelectedCategory = Categories[0];
        Search = "";
        Filter();
        UpdateSelection();
        Status = Loc.T("install.bundle.imported", ByteSize.Count(ids.Count));
    }

    private bool CanInstall() => IsIdle && SelectedCount > 0;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        var selected = _all.Where(i => i.IsChecked).ToList();
        IsBusy = true;
        Output.Clear();
        var ok = 0;
        try
        {
            for (var i = 0; i < selected.Count; i++)
            {
                Status = Loc.T("install.installing", selected[i].Name, i + 1, selected.Count);
                if (await _inventory.InstallAsync(selected[i].App.WingetId, line => Dispatcher.UIThread.Post(() => Output.Add(line))))
                {
                    ok++;
                    selected[i].IsInstalled = true;
                    selected[i].IsChecked = false;
                }
            }
            Status = Loc.T("install.done", ByteSize.Count(ok), ByteSize.Count(selected.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }
}
