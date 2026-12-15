using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.Hardware;
using Mop.Core.Programs;
using Mop.Platform.Windows.Hardware;
using Mop.Core.Repair;
using Mop.Core.Startup;
using Mop.Platform.Windows.Programs;
using Mop.Platform.Windows.Startup;
using Mop.Platform.Windows.Tweaks;
using Mop.Core.Tweaks;
using Mop.Core.Settings;
using Mop.Platform.Windows;

namespace Mop.App;

/// <summary>Uygulamanın tek bileşim noktası: platform servisleri burada seçilir.</summary>
internal static class Services
{
    public static AppSettings Settings { get; } = AppSettings.Load(AppPaths.SettingsFile);

    public static ISystemInfo SystemInfo { get; } = new WindowsSystemInfo();

    public static IElevation Elevation { get; } = new WindowsElevation();

    public static IFileActions Files { get; } = new WindowsFileActions();

    public static Mop.Core.DiskAnalysis.IMftScanner MftScanner { get; } = new Mop.Platform.Windows.DiskAnalysis.WindowsMftReader(Elevation);

    public static Mop.Core.DiskAnalysis.IDeletedFileRecovery DeletedRecovery { get; } = new Mop.Platform.Windows.DiskAnalysis.WindowsDeletedRecovery(Elevation);

    public static IAppInventory Apps { get; } = new WindowsAppInventory(Elevation, Files);

    public static IStartupManager Startup { get; } = new WindowsStartupManager(Elevation);

    public static IHardwareInfo Hardware { get; } = new WindowsHardwareInfo(Elevation);

    public static IDiskActivityMonitor DiskActivity { get; } = new WindowsDiskActivityMonitor();

    public static ILiveSensorReader LiveSensors { get; } = new WindowsLiveSensors();

    public static Mop.Core.Diagnostics.ICrashHistory Crashes { get; } = new Mop.Platform.Windows.Diagnostics.WindowsCrashHistory();

    public static Mop.Core.Network.INetworkTools Network { get; } = new Mop.Platform.Windows.Network.WindowsNetworkTools(Elevation);

    public static Mop.Core.Network.IHostsEditor Hosts { get; } = new Mop.Platform.Windows.Network.WindowsHostsEditor(Elevation);

    public static Mop.Core.Network.IAppFirewall Firewall { get; } = new Mop.Platform.Windows.Network.WindowsAppFirewall(Elevation);

    public static Mop.Core.SystemTools.IPathManager PathManager { get; } = new Mop.Platform.Windows.SystemTools.WindowsPathManager(Elevation);

    public static Mop.Core.SystemTools.IUserFoldersManager UserFolders { get; } = new Mop.Platform.Windows.SystemTools.WindowsUserFolders();

    public static Mop.Core.Features.IFeatureInventory Features { get; } = new Mop.Platform.Windows.Features.WindowsFeatures();

    /// <summary>Dosyayı ya da adresi varsayılan uygulamasıyla açar (ör. pil raporu tarayıcıda).</summary>
    public static void OpenWithShell(string path) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });

    private static readonly Lazy<TweakService> LazyTweaks = new(() => WindowsTweaks.CreateService(Elevation));

    public static TweakService Tweaks => LazyTweaks.Value;

    public static IReadOnlyList<(string Id, string Label)> TweakCategories =>
        WindowsTweakCatalog.Load(Mop.Core.Localization.Loc.Language, Environment.OSVersion.Version.Build).Categories.Select(c => (c.Id, c.Label)).ToList();

    public static void RestartExplorer() => WindowsShell.RestartExplorer();

    private static readonly Lazy<WindowsCleaningPlatform> CleaningPlatform = new(() => new WindowsCleaningPlatform(Settings));

    private static readonly Lazy<CleanupService> LazyCleanup = new(() => new CleanupService(CleaningPlatform.Value, Elevation));

    /// <summary>Hariç tutma listesi değişince kaydeder ve hemen uygular.</summary>
    public static void SetExclusions(IEnumerable<string> folders)
    {
        Settings.Exclusions = folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        SaveSettings();
        CleaningPlatform.Value.Guard.SetUserExclusions(Settings.Exclusions);
    }

    /// <summary>Çerezleri korunan siteler değişince kaydeder ve hemen uygular.</summary>
    public static void SetKeepCookies(IEnumerable<string> domains)
    {
        Settings.KeepCookies = domains.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        SaveSettings();
        CleaningPlatform.Value.Guard.SetKeepCookies(Settings.KeepCookies);
    }

    /// <summary>Temizlik motoru; tanımlar ilk kullanımda yüklenir.</summary>
    public static CleanupService Cleanup => LazyCleanup.Value;

    private static readonly Lazy<RepairService> LazyRepair = new(() => new RepairService(new WindowsRepairPlatform(), Elevation));

    public static RepairService Repair => LazyRepair.Value;

    public static void SaveSettings() => Settings.Save(AppPaths.SettingsFile);

    public static void OpenLogFolder() => WindowsShell.OpenFolder(AppPaths.LogDir);
}
