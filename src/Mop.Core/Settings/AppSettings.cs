using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Logging;

namespace Mop.Core.Settings;

public enum ThemeMode
{
    System,
    Light,
    Dark,
}

public sealed class AppSettings
{
    /// <summary>"tr" veya "en". Boşsa sistem diline göre seçilir.</summary>
    public string? Language { get; set; }

    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>Temizliğin asla dokunmayacağı klasörler.</summary>
    public List<string> Exclusions { get; set; } = [];

    /// <summary>Başka diske taşınıp yerine bağlantı bırakılan klasörler (geri taşınabilsin diye).</summary>
    public List<string> MovedFolders { get; set; } = [];

    /// <summary>Çerez temizliğinde oturumu korunan siteler.</summary>
    public List<string> KeepCookies { get; set; } =
        ["google.com", "youtube.com", "github.com", "microsoft.com", "live.com", "outlook.com"];

    /// <summary>Açılışta GitHub Releases üzerinden yeni sürüm kontrolü (isteğe bağlı).</summary>
    public bool CheckUpdatesOnStartup { get; set; }

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize(File.ReadAllText(path), SettingsJsonContext.Default.AppSettings) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Warn($"Settings could not be read, defaults are used: {ex.Message}");
        }
        return new();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, SettingsJsonContext.Default.AppSettings));
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
