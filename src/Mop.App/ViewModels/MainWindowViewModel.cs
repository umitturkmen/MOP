using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mop.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(string? startPage)
    {
        var cleanup = new CleanupViewModel(Services.Cleanup);
        var home = new HomeViewModel(Services.SystemInfo, cleanup, page => CurrentPage = page);
        PageViewModel[] modules =
        [
            cleanup,
            new ModulePlaceholderViewModel("repair", "\uE90F", "v0.1.2"),
            new ModulePlaceholderViewModel("disk", "\uEDA2", "v0.1.3"),
            new ModulePlaceholderViewModel("programs", "\uE71D", "v0.1.4"),
            new ModulePlaceholderViewModel("startup", "\uE7E8", "v0.1.4"),
        ];
        home.Modules = modules;

        Pages = [home, .. modules];
        Settings = new SettingsViewModel(Services.Elevation);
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
