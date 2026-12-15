namespace Mop.Core.Startup;

public enum StartupSource
{
    /// <summary>HKCU\...\Run</summary>
    RunUser,

    /// <summary>HKLM\...\Run (64 bit)</summary>
    RunMachine,

    /// <summary>HKLM\WOW6432Node\...\Run (32 bit)</summary>
    RunMachine32,

    /// <summary>Kullanıcının Başlangıç klasörü</summary>
    FolderUser,

    /// <summary>Tüm kullanıcıların Başlangıç klasörü</summary>
    FolderCommon,

    /// <summary>Microsoft dışı zamanlanmış görev</summary>
    ScheduledTask,
}

public sealed record StartupItem(
    string Name,
    StartupSource Source,
    string Command,
    bool Enabled,
    bool RequiresAdmin,
    string? FilePath = null,
    string? Publisher = null,
    /// <summary>Zamanlanmış görevlerde görev klasörü (ör. \Google\).</summary>
    string? TaskPath = null)
{
    public string Key => $"{Source}|{TaskPath}{Name}";
}

public interface IStartupManager
{
    IReadOnlyList<StartupItem> List();

    /// <summary>Silmeden açar/kapatır (Görev Yöneticisi'nin kullandığı yöntem). Başarılıysa true.</summary>
    Task<bool> SetEnabledAsync(StartupItem item, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Zamanlanmış görevi şimdi çalıştırır ya da durdurur.</summary>
    Task<bool> RunTaskAsync(StartupItem item, bool start, CancellationToken cancellationToken = default);

    /// <summary>Zamanlanmış görevi siler; önce XML yedeği veri klasörüne alınır.</summary>
    Task<bool> DeleteTaskAsync(StartupItem item, CancellationToken cancellationToken = default);
}
