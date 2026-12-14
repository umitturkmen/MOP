using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Settings;
using Mop.Platform.Windows;

namespace Mop.App;

/// <summary>Uygulamanın tek bileşim noktası: platform servisleri burada seçilir.</summary>
internal static class Services
{
    public static ISystemInfo SystemInfo { get; } = new WindowsSystemInfo();

    public static IElevation Elevation { get; } = new WindowsElevation();

    public static AppSettings Settings { get; } = AppSettings.Load(AppPaths.SettingsFile);

    public static void SaveSettings() => Settings.Save(AppPaths.SettingsFile);

    public static void OpenLogFolder() => WindowsShell.OpenFolder(AppPaths.LogDir);
}
