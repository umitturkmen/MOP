namespace Mop.Core;

/// <summary>Uygulamanın ayar ve log dosyalarını tuttuğu klasörler.</summary>
public static class AppPaths
{
    /// <summary>
    /// Ayar, log ve yedeklerin yeri. EXE'nin yanında "portable" adlı bir dosya varsa taşınabilir moddur:
    /// her şey EXE'nin yanındaki Data klasörüne yazılır ve bilgisayarda iz kalmaz.
    /// </summary>
    public static string DataDir { get; } = IsPortable
        ? Path.Combine(AppContext.BaseDirectory, "Data")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MOP");

    public static bool IsPortable => File.Exists(Path.Combine(AppContext.BaseDirectory, "portable"));

    public static string LogDir { get; } = Path.Combine(DataDir, "logs");

    public static string SettingsFile { get; } = Path.Combine(DataDir, "settings.json");

    /// <summary>Kullanıcının indirdiği Winapp2.ini (varsa ek temizleyiciler).</summary>
    public static string Winapp2File { get; } = Path.Combine(DataDir, "winapp2.ini");
}
