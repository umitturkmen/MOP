using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Mop.App.ViewModels;
using Mop.App.Views;
using Mop.Core.Localization;
using Mop.Core.Settings;

namespace Mop.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) =>
            Mop.Core.Logging.Log.Error("Unhandled UI exception.", e.Exception);
        Loc.SetLanguage(Loc.Resolve(Services.Settings.Language));
        ApplyTheme(Services.Settings.Theme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string? startPage = null;
            string? scanPath = null;
            var args = desktop.Args;
            if (args is not null)
            {
                for (var i = 0; i < args.Length - 1; i++)
                {
                    if (args[i] == "--page")
                        startPage = args[i + 1];
                    else if (args[i] == "--scan")
                        scanPath = args[i + 1];
                }
            }
            var win = CreateMainWindow(startPage);
            desktop.MainWindow = win;
            if (!string.IsNullOrWhiteSpace(scanPath) && win.DataContext is MainWindowViewModel main
                && main.Pages.OfType<DiskViewModel>().FirstOrDefault() is { } diskVm)
            {
                diskVm.ScanCommand.Execute(scanPath);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static void ApplyTheme(ThemeMode mode)
    {
        if (Current is null)
            return;
        Current.RequestedThemeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    /// <summary>Dil değişince metinler yeniden yüklensin diye ana pencere yeniden kurulur.</summary>
    public static void ReloadMainWindow(string startPage)
    {
        if (Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop || desktop.MainWindow is not { } old)
            return;

        var window = CreateMainWindow(startPage);
        window.Position = old.Position;
        window.Width = old.Width;
        window.Height = old.Height;
        window.WindowState = old.WindowState;
        desktop.MainWindow = window;
        window.Show();
        old.Close();
    }

    private static MainWindow CreateMainWindow(string? startPage) =>
        new() { DataContext = new MainWindowViewModel(startPage) };
}
