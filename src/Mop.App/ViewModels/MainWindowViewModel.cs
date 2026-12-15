using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mop.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(string? startPage)
    {
        var cleanup = new CleanupViewModel(Services.Cleanup);
        var repair = new RepairViewModel(Services.Repair, Services.Crashes);
        var privacy = new PrivacyViewModel(() => Services.Tweaks, () => Services.TweakCategories);
        HomeViewModel? home = null;
        var scanResults = new ScanResultsViewModel(() =>
        {
            if (home is not null)
            {
                CurrentPage = home;
                _ = home.ScanAsync();
            }
        });
        home = new HomeViewModel(Services.SystemInfo, scanResults, page => CurrentPage = page);
        PageViewModel[] modules =
        [
            cleanup,
            repair,
            new DiskViewModel(Services.Files, Services.MftScanner, Services.DeletedRecovery),
            new ProgramsViewModel(Services.Apps),
            new InstallViewModel(Services.Apps, Mop.Platform.Windows.Programs.AppCatalog.Load()),
            new FeaturesViewModel(Services.Features, Services.Repair, new EdgeTools(
                Mop.Platform.Windows.Programs.EdgeRemover.IsInstalled,
                async () => (await Mop.Platform.Windows.Programs.EdgeRemover.RemoveAsync(Services.Elevation)).ToString(),
                output => Services.Apps.InstallAsync("Microsoft.Edge", output)), Services.UserFolders),
            new StartupViewModel(Services.Startup, new Mop.Platform.Windows.Startup.WindowsContextMenu(Services.Elevation), new Mop.Platform.Windows.Startup.WindowsUserShortcuts()),
            privacy,
            new NetworkViewModel(Services.Network, Services.Hosts, Services.Firewall),
            new HardwareViewModel(Services.Hardware, Services.PathManager, Services.DiskActivity, Services.LiveSensors),
        ];
        home.Modules = modules;

        Pages = [home, .. modules];
        Settings = new SettingsViewModel(Services.Elevation, cleanup, privacy);
        CurrentPage = startPage == Settings.Key ? Settings : Pages.FirstOrDefault(p => p.Key == startPage) ?? home;
    }

    /// <summary>Yan menünün üst kısmı: ana sayfa ve modüller.</summary>
    public IReadOnlyList<PageViewModel> Pages { get; }

    /// <summary>Yan menünün altında ayrı duran ayarlar sayfası.</summary>
    public SettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPage), nameof(IsSettingsActive))]
    public partial PageViewModel CurrentPage { get; set; }

    /// <summary>Menü listesindeki seçim; ayarlar açıkken boş kalır.</summary>
    public PageViewModel? SelectedPage
    {
        get => Pages.Contains(CurrentPage) ? CurrentPage : null;
        set
        {
            if (value is not null)
                CurrentPage = value;
        }
    }

    public bool IsSettingsActive => CurrentPage == Settings;

    [RelayCommand]
    private void ShowSettings() => CurrentPage = Settings;
}
