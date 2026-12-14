using Mop.Core.Settings;

namespace Mop.Tests;

public class SettingsTests
{
    [Fact]
    public void Settings_round_trip_through_disk()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mop-test-{Guid.NewGuid():N}", "settings.json");
        new AppSettings { Language = "en", Theme = ThemeMode.Dark }.Save(path);

        var loaded = AppSettings.Load(path);

        Assert.Equal("en", loaded.Language);
        Assert.Equal(ThemeMode.Dark, loaded.Theme);
        Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
    }

    [Fact]
    public void Corrupt_settings_file_gives_defaults()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "{ not json");

        var loaded = AppSettings.Load(path);

        Assert.Null(loaded.Language);
        Assert.Equal(ThemeMode.System, loaded.Theme);
        File.Delete(path);
    }
}
