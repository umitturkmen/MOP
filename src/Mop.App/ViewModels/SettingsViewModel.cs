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
    private readonly CleanupViewModel? _cleanup;
    private readonly PrivacyViewModel? _privacy;
    private List<string> _lastRepairTasks = ["restore_point", "dns_flush"];

    public SettingsViewModel(IElevation elevation, CleanupViewModel? cleanup = null, PrivacyViewModel? privacy = null) : base("settings", "\uE713")
    {
        _elevation = elevation;
        _cleanup = cleanup;
        _privacy = privacy;
        SelectedLanguage = Languages.First(l => l.Value == Loc.Language);
        SelectedTheme = Themes.First(t => t.Value == Services.Settings.Theme);
        CheckUpdatesOnStartup = Services.Settings.CheckUpdatesOnStartup;
        _ = LoadAutoCleanAsync();
        if (CheckUpdatesOnStartup)
            _ = CheckUpdatesAsync();
    }

    // --- Winapp2 ---

    private const string Winapp2Url = "https://raw.githubusercontent.com/MoscaDotTo/Winapp2/master/Winapp2.ini";

    [ObservableProperty]
    public partial string Winapp2Status { get; private set; } = Winapp2Text();

    public bool HasWinapp2 => File.Exists(Mop.Core.AppPaths.Winapp2File);

    private static string Winapp2Text()
    {
        var file = new FileInfo(Mop.Core.AppPaths.Winapp2File);
        return file.Exists ? Loc.T("settings.winapp2.installed", file.LastWriteTime.ToString("d", Mop.Core.Formatting.ByteSize.Culture)) : Loc.T("settings.winapp2.none");
    }

    [RelayCommand]
    private async Task DownloadWinapp2Async()
    {
        Winapp2Status = Loc.T("settings.winapp2.downloading");
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MOP");
            var text = await http.GetStringAsync(Winapp2Url);
            // Beklenen dosya mı: Winapp2 başlığı ve en az birkaç yüz giriş.
            if (!text.Contains("Winapp2", StringComparison.Ordinal) || text.Split("\n[", StringSplitOptions.None).Length < 500)
            {
                Winapp2Status = Loc.T("settings.winapp2.failed");
                return;
            }
            Directory.CreateDirectory(Mop.Core.AppPaths.DataDir);
            var temp = Mop.Core.AppPaths.Winapp2File + ".tmp";
            await File.WriteAllTextAsync(temp, text);
            File.Move(temp, Mop.Core.AppPaths.Winapp2File, overwrite: true);
            Services.Cleanup.ReloadCatalog();
            App.ReloadMainWindow(Key);
        }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            Mop.Core.Logging.Log.Warn($"Winapp2 download failed: {ex.Message}");
            Winapp2Status = Loc.T("settings.winapp2.failed");
        }
    }

    [RelayCommand]
    private void RemoveWinapp2()
    {
        File.Delete(Mop.Core.AppPaths.Winapp2File);
        Services.Cleanup.ReloadCatalog();
        App.ReloadMainWindow(Key);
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

    [ObservableProperty]
    public partial string? SupportBundleStatus { get; private set; }

    [ObservableProperty]
    public partial bool IsCreatingSupportBundle { get; private set; }

    public async Task CreateSupportBundleAsync(Stream destination)
    {
        if (IsCreatingSupportBundle)
            return;
        IsCreatingSupportBundle = true;
        SupportBundleStatus = Loc.T("settings.support.creating");
        try
        {
            var summary = await Services.Hardware.GetSummaryAsync();
            var report = Mop.Core.Diagnostics.SupportBundle.FormatSystemReport(summary, Version);
            var result = await Task.Run(() => Mop.Core.Diagnostics.SupportBundle.Create(
                destination,
                Mop.Core.AppPaths.LogDir,
                Mop.Core.AppPaths.SettingsFile,
                report,
                Version));
            SupportBundleStatus = Loc.T("settings.support.done", result.LogFileCount);
        }
        catch (Exception ex)
        {
            Log.Error("Creating support bundle failed.", ex);
            SupportBundleStatus = Loc.T("settings.support.failed", ex.Message);
        }
        finally
        {
            IsCreatingSupportBundle = false;
        }
    }

    // --- Profiller ve ön ayarlar ---

    [ObservableProperty]
    public partial string? ProfileStatus { get; private set; }

    [RelayCommand]
    private Task ApplyMinimalProfileAsync() => ApplyPresetAsync(Mop.Core.Profiles.ProfilePreset.Minimal);

    [RelayCommand]
    private Task ApplyStandardProfileAsync() => ApplyPresetAsync(Mop.Core.Profiles.ProfilePreset.Standard);

    [RelayCommand]
    private Task ApplyAdvancedProfileAsync() => ApplyPresetAsync(Mop.Core.Profiles.ProfilePreset.Advanced);

    private async Task ApplyPresetAsync(Mop.Core.Profiles.ProfilePreset preset)
    {
        var cleaners = await Task.Run(() => Services.Cleanup.Detected().ToList());
        var tweaks = await Task.Run(() => Services.Tweaks.Tweaks);
        var profile = Mop.Core.Profiles.BuiltInProfiles.Build(preset, cleaners, tweaks);
        var label = Loc.T($"settings.profiles.{preset.ToString().ToLowerInvariant()}");
        await ApplyProfileAsync(profile, label);
    }

    public async Task<string> ExportProfileJsonAsync()
    {
        var cleanupKeys = _cleanup is null ? [] : await _cleanup.GetSelectedOptionKeysAsync();
        var tweakIds = _privacy is null ? [] : await _privacy.GetDesiredTweakIdsAsync();
        var profile = new Mop.Core.Profiles.MopProfile
        {
            Name = "MOP",
            CleanupOptions = cleanupKeys.ToList(),
            PrivacyTweaks = tweakIds.ToList(),
            RepairTasks = _lastRepairTasks.ToList(),
        };
        ProfileStatus = Loc.T("settings.profiles.exported", profile.CleanupOptions.Count, profile.PrivacyTweaks.Count);
        return Mop.Core.Profiles.MopProfile.Serialize(profile);
    }

    public async Task ImportProfileJsonAsync(string json)
    {
        var profile = Mop.Core.Profiles.MopProfile.Deserialize(json);
        if (profile is null)
        {
            ProfileStatus = Loc.T("settings.profiles.invalid");
            return;
        }
        await ApplyProfileAsync(profile, string.IsNullOrWhiteSpace(profile.Name) ? "JSON" : profile.Name);
    }

    private async Task ApplyProfileAsync(Mop.Core.Profiles.MopProfile profile, string label)
    {
        var cleanCount = _cleanup is null ? 0 : await _cleanup.ApplyOptionSelectionAsync(profile.CleanupOptions);
        var tweakCount = _privacy is null ? 0 : await _privacy.ApplyTweakSelectionAsync(profile.PrivacyTweaks);
        _lastRepairTasks = profile.RepairTasks.ToList();
        ProfileStatus = Loc.T("settings.profiles.applied", label, cleanCount, tweakCount);
    }

    // --- Güncelleme kontrolü (GitHub Releases) ---

    [ObservableProperty]
    public partial bool CheckUpdatesOnStartup { get; set; }

    partial void OnCheckUpdatesOnStartupChanged(bool value)
    {
        if (Services.Settings.CheckUpdatesOnStartup == value)
            return;
        Services.Settings.CheckUpdatesOnStartup = value;
        Services.SaveSettings();
    }

    [ObservableProperty]
    public partial string? UpdateStatus { get; private set; }

    [ObservableProperty]
    public partial string? ReleaseUrl { get; private set; }

    [ObservableProperty]
    public partial bool IsCheckingUpdates { get; private set; }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        if (IsCheckingUpdates)
            return;
        IsCheckingUpdates = true;
        ReleaseUrl = null;
        UpdateStatus = Loc.T("settings.updates.checking");
        try
        {
            var current = typeof(SettingsViewModel).Assembly.GetName().Version ?? new Version(0, 6, 0);
            var result = await Mop.Core.Updates.UpdateChecker.CheckAsync(current);
            if (result.Failed)
            {
                UpdateStatus = Loc.T("settings.updates.failed");
            }
            else if (result.IsAvailable && result.Latest is { } latest)
            {
                UpdateStatus = Loc.T("settings.updates.available", latest.TagName);
                ReleaseUrl = latest.Url;
            }
            else
            {
                UpdateStatus = Loc.T("settings.updates.uptodate", Version);
            }
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    private void OpenReleaseUrl()
    {
        if (!string.IsNullOrWhiteSpace(ReleaseUrl))
            Services.OpenWithShell(ReleaseUrl);
    }
}
