using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Abstractions;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Settings;
using Mop.Platform.Windows;

namespace Mop.App.ViewModels;

public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly IElevation _elevation;

    public SettingsViewModel(IElevation elevation) : base("settings", "\uE713")
    {
        _elevation = elevation;
        SelectedLanguage = Languages.First(l => l.Value == Loc.Language);
        SelectedTheme = Themes.First(t => t.Value == Services.Settings.Theme);
        _ = LoadAutoCleanAsync();
    }

    /// <summary>Temizliğin asla dokunmayacağı klasörler.</summary>
    public System.Collections.ObjectModel.ObservableCollection<string> Exclusions { get; } = new(Services.Settings.Exclusions);

    public string PortableText { get; } = Mop.Core.AppPaths.IsPortable
        ? Loc.T("settings.portable.on", Mop.Core.AppPaths.DataDir)
        : Loc.T("settings.portable.off", Mop.Core.AppPaths.DataDir);

    public void AddExclusion(string folder)
    {
        if (Exclusions.Contains(folder, StringComparer.OrdinalIgnoreCase))
            return;
        Exclusions.Add(folder);
        Services.SetExclusions(Exclusions);
    }

    [RelayCommand]
    private void RemoveExclusion(string folder)
    {
        Exclusions.Remove(folder);
        Services.SetExclusions(Exclusions);
    }

    /// <summary>Çerez temizliğinde oturumu korunan siteler.</summary>
    public System.Collections.ObjectModel.ObservableCollection<string> KeepCookies { get; } = new(Services.Settings.KeepCookies);

    [ObservableProperty]
    public partial string NewKeepCookie { get; set; } = "";

    [RelayCommand]
    private void AddKeepCookie()
    {
        var domain = Mop.Core.Cleaning.BrowserDatabases.NormalizeDomain(NewKeepCookie);
        NewKeepCookie = "";
        if (domain is null || KeepCookies.Contains(domain, StringComparer.OrdinalIgnoreCase))
            return;
        KeepCookies.Add(domain);
        Services.SetKeepCookies(KeepCookies);
    }

    [RelayCommand]
    private void RemoveKeepCookie(string domain)
    {
        KeepCookies.Remove(domain);
        Services.SetKeepCookies(KeepCookies);
    }

    public IReadOnlyList<Choice<AutoCleanFrequency>> AutoCleanChoices { get; } =
        Enum.GetValues<AutoCleanFrequency>().Select(f => new Choice<AutoCleanFrequency>(f, Loc.T($"autoclean.{f}"))).ToList();

    private bool _loadingAutoClean = true;

    [ObservableProperty]
    public partial Choice<AutoCleanFrequency>? SelectedAutoClean { get; set; }

    [ObservableProperty]
    public partial string? AutoCleanStatus { get; private set; }

    private async Task LoadAutoCleanAsync()
    {
        var current = await Task.Run(AutoCleanSchedule.Current);
        SelectedAutoClean = AutoCleanChoices.First(c => c.Value == current);
        _loadingAutoClean = false;
    }

    async partial void OnSelectedAutoCleanChanged(Choice<AutoCleanFrequency>? value)
    {
        if (_loadingAutoClean || value is null)
            return;
        var ok = await Task.Run(() => AutoCleanSchedule.Set(value.Value, Environment.ProcessPath!));
        AutoCleanStatus = ok ? Loc.T("settings.autoclean.saved") : Loc.T("settings.autoclean.failed");
    }

    public IReadOnlyList<Choice<string>> Languages { get; } = [new("tr", "Türkçe"), new("en", "English")];

    public IReadOnlyList<Choice<ThemeMode>> Themes { get; } =
    [
        new(ThemeMode.System, Loc.T("theme.system")),
        new(ThemeMode.Light, Loc.T("theme.light")),
        new(ThemeMode.Dark, Loc.T("theme.dark")),
    ];

    public string Version { get; } = typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "?";

    [ObservableProperty]
    public partial Choice<string> SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial Choice<ThemeMode> SelectedTheme { get; set; }

    [ObservableProperty]
    public partial string? ElevationStatus { get; set; }

    partial void OnSelectedLanguageChanged(Choice<string> value)
    {
        if (value.Value == Loc.Language)
            return;
        Services.Settings.Language = value.Value;
        Services.SaveSettings();
        Loc.SetLanguage(value.Value);
        App.ReloadMainWindow(startPage: Key);
    }

    partial void OnSelectedThemeChanged(Choice<ThemeMode> value)
    {
        if (value.Value == Services.Settings.Theme)
            return;
        Services.Settings.Theme = value.Value;
        Services.SaveSettings();
        App.ApplyTheme(value.Value);
    }

    [RelayCommand]
    private async Task TestElevationAsync()
    {
        ElevationStatus = Loc.T("settings.admin.running");
        try
        {
            var code = await _elevation.RunElevatedAsync(ElevatedCommand.SelfTest, []);
            ElevationStatus = code == ElevatedCommand.Ok ? Loc.T("settings.admin.ok") : Loc.T("settings.admin.failed", code);
        }
        catch (OperationCanceledException)
        {
            ElevationStatus = Loc.T("settings.admin.cancelled");
        }
        catch (Exception ex)
        {
            Log.Error("Elevation test failed.", ex);
            ElevationStatus = Loc.T("settings.admin.failed", ex.Message);
        }
    }

    [RelayCommand]
    private static void OpenLogs() => Services.OpenLogFolder();
}
