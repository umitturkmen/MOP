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
    private readonly IReadOnlyList<CatalogItem> _all;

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
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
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
        var ids = await _inventory.ListInstalledIdsAsync();
        foreach (var item in _all)
            item.IsInstalled = ids?.Contains(item.App.WingetId) == true;
        Status = ids is null ? Loc.T("programs.updates.unavailable") : null;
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
