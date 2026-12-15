using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Cleaning;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;

namespace Mop.App.ViewModels;

public sealed partial class CleanupViewModel : PageViewModel
{
    private readonly CleanupService _service;
    private readonly Task _loading;

    public CleanupViewModel(CleanupService service) : base("cleanup", "\uE74D")
    {
        _service = service;
        _loading = LoadAsync();
    }

    [ObservableProperty]
    public partial IReadOnlyList<CleanupCategoryViewModel> Categories { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(CleanCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string Status { get; private set; } = Loc.T("cleanup.notanalyzed");

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CleanCommand))]
    public partial bool HasResults { get; private set; }

    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    public partial string? ConfirmText { get; private set; }

    /// <summary>Son analizde seçili öğelerin toplam boyutu (ana sayfa da bunu gösterir).</summary>
    [ObservableProperty]
    public partial long? FoundBytes { get; private set; }

    private IEnumerable<CleanupOptionViewModel> AllOptions => Categories.SelectMany(c => c.Cleaners).SelectMany(c => c.Options);

    public async Task<IReadOnlyList<string>> GetSelectedOptionKeysAsync()
    {
        await _loading;
        return AllOptions.Where(o => o.IsChecked).Select(o => $"{o.Cleaner.Id}.{o.Option.Id}").ToList();
    }

    public async Task<int> ApplyOptionSelectionAsync(IReadOnlyCollection<string> keys)
    {
        await _loading;
        var set = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        var matched = 0;
        foreach (var option in AllOptions)
        {
            var isMatch = set.Contains($"{option.Cleaner.Id}.{option.Option.Id}");
            option.IsChecked = isMatch;
            if (isMatch)
                matched++;
        }
        return matched;
    }

    private async Task LoadAsync()
    {
        var detected = await Task.Run(() => _service.Detected()
            .Select(c => new { Cleaner = c, Running = CleanupService.IsRunning(c) })
            .ToList());

        Categories = detected
            .GroupBy(d => d.Cleaner.Category)
            .OrderBy(g => g.Key)
            .Select(g => new CleanupCategoryViewModel(g.Key, g
                .OrderBy(d => d.Cleaner.Id.StartsWith("mop_", StringComparison.Ordinal) ? 0 : 1)
                .ThenBy(d => d.Cleaner.Label, StringComparer.CurrentCultureIgnoreCase)
                .Select(d => new CleanerItemViewModel(d.Cleaner, d.Running))
                .ToList()))
            .ToList();

        // Windows temizleyicisi açık başlar; çoğu kullanıcının asıl baktığı yer orası.
        if (Categories.FirstOrDefault()?.Cleaners.FirstOrDefault() is { Definition.Category: CleanerCategory.System } first)
            first.IsExpanded = true;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task AnalyzeAsync()
    {
        IsBusy = true;
        IsConfirming = false;
        try
        {
            await _loading;
            var selected = AllOptions.Where(o => o.IsChecked).ToList();
            foreach (var option in AllOptions)
                option.Result = null;

            var progress = new Progress<string>(name => Status = Loc.T("cleanup.analyzing", name));
            var results = await Task.Run(() => _service.AnalyzeAsync(selected.Select(o => (o.Cleaner, o.Option)).ToList(), progress));
            for (var i = 0; i < selected.Count; i++)
                selected[i].Result = results[i];

            var bytes = results.Sum(r => r.Bytes);
            var items = results.Sum(r => r.ItemCount);
            FoundBytes = bytes;
            HasResults = items > 0;
            Status = items > 0
                ? Loc.T("cleanup.found", ByteSize.Format(bytes), ByteSize.Count(items))
                : Loc.T("cleanup.found.none");
        }
        catch (Exception ex)
        {
            Log.Error("Cleanup analysis failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanClean() => IsIdle && HasResults;

    /// <summary>Hemen silmez: önce ne kadar şeyin kalıcı olarak gideceğini gösterir.</summary>
    [RelayCommand(CanExecute = nameof(CanClean))]
    private void Clean()
    {
        var bytes = AllOptions.Where(o => o.IsChecked && o.Result is not null).Sum(o => o.Result!.Bytes);
        ConfirmText = Loc.T("cleanup.confirm", ByteSize.Format(bytes));
        IsConfirming = true;
    }

    [RelayCommand]
    private void CancelClean() => IsConfirming = false;

    [RelayCommand]
    private async Task ConfirmCleanAsync()
    {
        IsConfirming = false;
        IsBusy = true;
        Status = Loc.T("cleanup.cleaning");
        try
        {
            var scans = AllOptions.Where(o => o.IsChecked && o.Result is not null).Select(o => o.Result!).ToList();
            var report = await _service.CleanAsync(scans);

            var parts = new List<string> { Loc.T("cleanup.done", ByteSize.Format(report.BytesFreed), ByteSize.Count(report.ItemsDeleted)) };
            if (report.ItemsFailed > 0)
                parts.Add(Loc.T("cleanup.done.failed", ByteSize.Count(report.ItemsFailed)));
            if (report.ElevationDeclined)
                parts.Add(Loc.T("cleanup.done.declined"));
            Status = string.Join(" ", parts);

            foreach (var option in AllOptions)
                option.Result = null;
            HasResults = false;
            FoundBytes = null;
        }
        catch (Exception ex)
        {
            Log.Error("Cleanup failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
