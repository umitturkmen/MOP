using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Abstractions;
using Mop.Core.Formatting;
using Mop.Core.Localization;

namespace Mop.App.ViewModels;

public sealed partial class HomeViewModel : PageViewModel
{
    private readonly SystemSummary _summary;
    private readonly CleanupViewModel _cleanup;
    private readonly Action<PageViewModel> _navigate;

    public HomeViewModel(ISystemInfo systemInfo, CleanupViewModel cleanup, Action<PageViewModel> navigate) : base("home", "\uE80F")
    {
        _summary = systemInfo.GetSummary();
        _cleanup = cleanup;
        _navigate = navigate;
        _cleanup.PropertyChanged += OnCleanupChanged;
    }

    public string OsName => _summary.OsName;
    public string OsVersion => _summary.OsVersion;
    public string Architecture => _summary.Architecture;
    public string MachineName => _summary.MachineName;
    public string AdminStatus => Loc.T(_summary.IsElevated ? "home.admin.yes" : "home.admin.no");

    /// <summary>Ana sayfada listelenen modüller (ana pencere doldurur).</summary>
    public IReadOnlyList<PageViewModel> Modules { get; set; } = [];

    public bool IsScanning => _cleanup.IsBusy;

    public bool HasScanned => _cleanup.FoundBytes is not null && !IsScanning;

    public string HeroTitle => _cleanup.FoundBytes switch
    {
        null => Loc.T("home.hero.title"),
        0 => Loc.T("home.hero.clean"),
        var bytes => Loc.T("home.hero.found", ByteSize.Format(bytes.Value)),
    };

    public string HeroText => _cleanup.FoundBytes is > 0 ? Loc.T("home.hero.found.text") : Loc.T("home.hero.text");

    public string? ScanStatus => IsScanning ? _cleanup.Status : null;

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (_cleanup.AnalyzeCommand.CanExecute(null))
            await _cleanup.AnalyzeAsync();
    }

    [RelayCommand]
    private void OpenCleanup() => _navigate(_cleanup);

    [RelayCommand]
    private void Open(PageViewModel page) => _navigate(page);

    private void OnCleanupChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsScanning));
        OnPropertyChanged(nameof(HasScanned));
        OnPropertyChanged(nameof(HeroTitle));
        OnPropertyChanged(nameof(HeroText));
        OnPropertyChanged(nameof(ScanStatus));
    }
}
