using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.Programs;
using Mop.Core.Repair;
using Mop.Core.Startup;
using Mop.Platform.Windows.Programs;
using Mop.Platform.Windows.Startup;
using Mop.Core.Settings;
using Mop.Platform.Windows;

namespace Mop.App;

/// <summary>Uygulamanın tek bileşim noktası: platform servisleri burada seçilir.</summary>
internal static class Services
{
    public static ISystemInfo SystemInfo { get; } = new WindowsSystemInfo();

    public static IElevation Elevation { get; } = new WindowsElevation();

    public static IFileActions Files { get; } = new WindowsFileActions();

    public static IAppInventory Apps { get; } = new WindowsAppInventory(Elevation, Files);

    public static IStartupManager Startup { get; } = new WindowsStartupManager(Elevation);

    private static readonly Lazy<CleanupService> LazyCleanup = new(() => new CleanupService(new WindowsCleaningPlatform(), Elevation));

    /// <summary>Temizlik motoru; tanımlar ilk kullanımda yüklenir.</summary>
    public static CleanupService Cleanup => LazyCleanup.Value;

    private static readonly Lazy<RepairService> LazyRepair = new(() => new RepairService(new WindowsRepairPlatform(), Elevation));

    public static RepairService Repair => LazyRepair.Value;

    public static AppSettings Settings { get; } = AppSettings.Load(AppPaths.SettingsFile);

    public static void SaveSettings() => Settings.Save(AppPaths.SettingsFile);

    public static void OpenLogFolder() => WindowsShell.OpenFolder(AppPaths.LogDir);
}
