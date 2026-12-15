using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Settings;

namespace Mop.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private const int HistoryCapacity = 24;
    private readonly LiveTelemetry _telemetry = new();
    private readonly List<double> _cpuSamples = Enumerable.Repeat(0.0, HistoryCapacity).ToList();
    private readonly List<double> _gpuSamples = Enumerable.Repeat(0.0, HistoryCapacity).ToList();
    private readonly List<double> _ramSamples = Enumerable.Repeat(0.0, HistoryCapacity).ToList();
    private readonly DispatcherTimer _telemetryTimer;
    private readonly HomeViewModel _home;
    private int _tickCount;
    private bool _readingSensors;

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
        _home = home;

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

        UpdateThemeIcon();
        SampleTelemetry();
        _ = SampleSensorsAsync();
        _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        _telemetryTimer.Tick += (_, _) =>
        {
            SampleTelemetry();
            _tickCount++;
            if (_tickCount % 2 == 0)
                _ = SampleSensorsAsync();
        };
        _telemetryTimer.Start();
    }

    public IReadOnlyList<PageViewModel> Pages { get; }
    public SettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPage), nameof(IsSettingsActive))]
    public partial PageViewModel CurrentPage { get; set; }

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

    // --- Açılır / Kapanır Sol Menü ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NavWidth), nameof(NavToggleIcon))]
    public partial bool IsNavExpanded { get; set; }

    public double NavWidth => IsNavExpanded ? 216 : 58;
    public string NavToggleIcon => IsNavExpanded ? "\uE76B" : "\uE700"; // Sol ok (daralt) / Hamburger (genişlet)

    [RelayCommand]
    private void ToggleNav() => IsNavExpanded = !IsNavExpanded;

    // --- F3 Zenginleştirilmiş Üst Canlı Telemetri Şeridi ---
    [ObservableProperty] public partial string CpuText { get; private set; } = "0%";
    [ObservableProperty] public partial string CpuTempText { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<double> CpuHistory { get; private set; } = [];

    [ObservableProperty] public partial string GpuText { get; private set; } = "—";
    [ObservableProperty] public partial string GpuTempText { get; private set; } = "";
    [ObservableProperty] public partial string GpuVramText { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<double> GpuHistory { get; private set; } = [];

    [ObservableProperty] public partial string RamText { get; private set; } = "0%";
    [ObservableProperty] public partial string RamDetail { get; private set; } = "";
    [ObservableProperty] public partial IReadOnlyList<double> RamHistory { get; private set; } = [];

    [ObservableProperty] public partial string DriveLabel { get; private set; } = "C:";
    [ObservableProperty] public partial string DrivePctText { get; private set; } = "0%";
    [ObservableProperty] public partial string DriveFreeText { get; private set; } = "";
    [ObservableProperty] public partial double DriveFraction { get; private set; }

    [ObservableProperty] public partial string UptimeText { get; private set; } = "";
    [ObservableProperty] public partial string ThemeIcon { get; private set; } = "\uE706";
    [ObservableProperty] public partial string ThemeLabel { get; private set; } = "";

    private void SampleTelemetry()
    {
        var (cpu, ramPct, usedRam, totalRam, uptime) = _telemetry.SampleFast();

        _cpuSamples.RemoveAt(0);
        _cpuSamples.Add(cpu);
        CpuHistory = _cpuSamples.ToArray();
        CpuText = $"{Math.Round(cpu):0}%";

        _ramSamples.RemoveAt(0);
        _ramSamples.Add(ramPct);
        RamHistory = _ramSamples.ToArray();
        RamText = $"{Math.Round(ramPct):0}%";
        if (totalRam > 0)
            RamDetail = $"{usedRam / (1024.0 * 1024 * 1024):0.#}/{totalRam / (1024.0 * 1024 * 1024):0} GB";

        UptimeText = uptime.TotalDays >= 1
            ? $"{(int)uptime.TotalDays}g {uptime.Hours:00}s"
            : $"{(int)uptime.TotalHours:00}s {uptime.Minutes:00}d";

        try
        {
            var sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            var drive = new DriveInfo(sysRoot);
            if (drive.IsReady && drive.TotalSize > 0)
            {
                var usedFrac = 1.0 - (double)drive.AvailableFreeSpace / drive.TotalSize;
                DriveLabel = drive.Name.TrimEnd('\\');
                DriveFraction = Math.Clamp(usedFrac, 0, 1);
                DrivePctText = $"{Math.Round(usedFrac * 100):0}%";
                DriveFreeText = Loc.T("f3.telemetry.free", ByteSize.Format(drive.AvailableFreeSpace));
            }
        }
        catch (Exception)
        {
        }
    }

    private async Task SampleSensorsAsync()
    {
        if (_readingSensors)
            return;
        _readingSensors = true;
        try
        {
            var gpu = await _telemetry.ReadGpuAsync();
            if (gpu is not null)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _gpuSamples.RemoveAt(0);
                    _gpuSamples.Add(gpu.LoadPercent);
                    GpuHistory = _gpuSamples.ToArray();
                    GpuText = $"{Math.Round(gpu.LoadPercent):0}%";
                    GpuTempText = gpu.TempC is { } t ? $"{Math.Round(t):0}°C" : "";
                    GpuVramText = gpu.UsedVramGb is { } u && gpu.TotalVramGb is { } tot ? $"{u:0.#}/{tot:0}G" : "";
                });
            }

            // CPU sıcaklığı her 3 sensör döngüsünde bir (yaklaşık 9 sn) okunur, düşük maliyetli.
            if (_tickCount % 6 == 0)
            {
                var cpuTemp = await _telemetry.ReadCpuTempAsync();
                if (cpuTemp is { } ct)
                    Dispatcher.UIThread.Post(() => CpuTempText = $"{Math.Round(ct):0}°C");
            }
        }
        finally
        {
            _readingSensors = false;
        }
    }

    [RelayCommand]
    private void GoHome() => CurrentPage = _home;

    [RelayCommand]
    private void QuickScan()
    {
        CurrentPage = _home;
        if (!_home.IsScanning)
            _ = _home.ScanAsync();
    }

    [RelayCommand]
    private void ShowSettings() => CurrentPage = Settings;

    [RelayCommand]
    private void ToggleTheme()
    {
        var isCurrentlyDark = Avalonia.Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
        var next = isCurrentlyDark ? ThemeMode.Light : ThemeMode.Dark;
        Services.Settings.Theme = next;
        Services.SaveSettings();
        App.ApplyTheme(next);
        UpdateThemeIcon();
    }

    private void UpdateThemeIcon()
    {
        var isDark = Services.Settings.Theme == ThemeMode.Dark
            || (Services.Settings.Theme == ThemeMode.System && Avalonia.Application.Current?.ActualThemeVariant == ThemeVariant.Dark);
        ThemeIcon = isDark ? "\uE706" : "\uE708";
        ThemeLabel = Loc.T(isDark ? "settings.theme.Light" : "settings.theme.Dark");
    }
}
