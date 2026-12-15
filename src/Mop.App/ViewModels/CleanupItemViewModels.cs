using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Cleaning;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Safety;

namespace Mop.App.ViewModels;

public sealed partial class CleanupOptionViewModel : ObservableObject
{
    public CleanupOptionViewModel(CleanerDefinition cleaner, CleanerOption option)
    {
        Cleaner = cleaner;
        Option = option;
        Label = Loc.TryT($"cleaner.{cleaner.Id}.{option.Id}") ?? Loc.TryT($"option.{option.Id}") ?? option.Label;
        Description = Loc.TryT($"cleaner.{cleaner.Id}.{option.Id}.desc") ?? (Loc.Language == "en" ? option.Description : null);
        IsChecked = option.Risk == CleanerRisk.Safe;
        Safety = SafetyClassifier.ForCleaner(cleaner, option);
    }

    public CleanerDefinition Cleaner { get; }
    public CleanerOption Option { get; }
    public string Label { get; }
    public string? Description { get; }
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public bool RequiresAdmin => Option.RequiresAdmin;
    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial OptionScanResult? Result { get; set; }

    public string SizeText => Result switch
    {
        null => "",
        { Bytes: 0, ItemCount: 0, AccessDenied: true } => Loc.T("cleanup.accessdenied"),
        { Bytes: 0, ItemCount: > 0 } r => Loc.T("cleanup.items", ByteSize.Count(r.ItemCount)),
        var r => ByteSize.Format(r.Bytes),
    };
}

public sealed partial class CleanerItemViewModel : ObservableObject
{
    private bool _updating;

    public CleanerItemViewModel(CleanerDefinition definition, bool isRunning)
    {
        Definition = definition;
        Label = Loc.TryT($"cleaner.{definition.Id}") ?? definition.Label;
        RunningText = isRunning ? Loc.T("cleanup.running", Label) : null;
        Options = definition.Options.Select(o => new CleanupOptionViewModel(definition, o)).ToList();
        foreach (var option in Options)
        {
            option.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(CleanupOptionViewModel.IsChecked) && !_updating)
                    OnPropertyChanged(nameof(AllChecked));
                if (e.PropertyName == nameof(CleanupOptionViewModel.Result))
                    OnPropertyChanged(nameof(TotalText));
            };
        }
    }

    public CleanerDefinition Definition { get; }
    public string Label { get; }
    public string? RunningText { get; }
    public bool IsRunning => RunningText is not null;
    public IReadOnlyList<CleanupOptionViewModel> Options { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chevron))]
    public partial bool IsExpanded { get; set; }

    /// <summary>Segoe Fluent Icons: aşağı ya da sağ ok.</summary>
    public string Chevron => IsExpanded ? "\uE70D" : "\uE76C";

    /// <summary>Hepsi seçiliyse true, hiçbiri değilse false, karışıksa null (üç durumlu kutu).</summary>
    public bool? AllChecked
    {
        get => Options.All(o => o.IsChecked) ? true : Options.Any(o => o.IsChecked) ? null : false;
        set
        {
            _updating = true;
            foreach (var option in Options)
                option.IsChecked = value ?? false;
            _updating = false;
            OnPropertyChanged();
        }
    }

    public string TotalText
    {
        get
        {
            var results = Options.Where(o => o.IsChecked && o.Result is not null).Select(o => o.Result!).ToList();
            return results.Count == 0 ? "" : ByteSize.Format(results.Sum(r => r.Bytes));
        }
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}

public sealed class CleanupCategoryViewModel(CleanerCategory category, IReadOnlyList<CleanerItemViewModel> cleaners)
{
    public string Title { get; } = Loc.T($"cleanup.cat.{category}");
    public IReadOnlyList<CleanerItemViewModel> Cleaners { get; } = cleaners;
}
