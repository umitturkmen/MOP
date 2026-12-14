namespace Mop.Core;

/// <summary>Uygulamanın ayar ve log dosyalarını tuttuğu klasörler.</summary>
public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MOP");

    public static string LogDir { get; } = Path.Combine(DataDir, "logs");

    public static string SettingsFile { get; } = Path.Combine(DataDir, "settings.json");
}
