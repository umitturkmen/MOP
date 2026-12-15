namespace Mop.Core.Programs;

public enum AppSource
{
    /// <summary>Klasik masaüstü programı (kaldırma bilgisi registry'de).</summary>
    Desktop,

    /// <summary>Microsoft Store / AppX paketi.</summary>
    Store,

    /// <summary>Steam oyunu; Steam'in kendi kaldırıcısıyla kaldırılır.</summary>
    Steam,

    /// <summary>Scoop paketi.</summary>
    Scoop,

    /// <summary>Chocolatey paketi.</summary>
    Chocolatey,

    /// <summary>Python pip paketi.</summary>
    Pip,

    /// <summary>Node.js npm global paketi.</summary>
    Npm,
}

/// <summary>Önceden yüklü uygulamalar için Win11Debloat'ın önerisi.</summary>
public enum BloatRating
{
    None,

    /// <summary>Güvenle kaldırılabilir (ör. Bing Haberler, Clipchamp).</summary>
    Safe,

    /// <summary>Kullanıyorsan kalsın, kullanmıyorsan kaldırılabilir.</summary>
    Optional,

    /// <summary>Kaldırılırsa sorun çıkarabilir (ör. Store, Edge, Hesap Makinesi).</summary>
    Unsafe,
}

public enum CertificateStatus
{
    NotFound,
    Verified,
    Unverified,
}

public sealed record InstalledApp(
    string Id,
    string Name,
    AppSource Source,
    string? Publisher = null,
    string? Version = null,
    long? SizeBytes = null,
    DateOnly? InstallDate = null,
    string? InstallLocation = null,
    string? UninstallCommand = null,
    string? QuietUninstallCommand = null,
    bool RequiresAdmin = false,
    BloatRating Bloat = BloatRating.None,
    string? BloatNote = null,
    CertificateStatus Certificate = CertificateStatus.NotFound,
    string? Architecture = null,
    bool RunsAtStartup = false,
    string? AboutUrl = null,
    bool IsSystemComponent = false,
    bool IsProtected = false,
    bool IsUpdate = false,
    bool IsUnregistered = false,
    bool HasMissingUninstaller = false,
    string? RegistryKeyPath = null);

/// <summary>Kurulabilecek bir uygulama (winutil kataloğu).</summary>
public sealed record CatalogApp(string Key, string Name, string Category, string? Description, string WingetId, bool OpenSource, string? Link);

/// <summary>winget veya ek paket yöneticilerinin (Scoop, Chocolatey, pip, npm) bildirdiği güncelleme.</summary>
public sealed record AppUpdate(string Name, string Id, string Version, string Available, string Source = "winget");

/// <summary>Kaldırmadan sonra kalan klasör ya da registry anahtarı.</summary>
public enum LeftoverKind
{
    /// <summary>Klasör ya da (IsRegistry ise) HKCU anahtarı.</summary>
    Folder,

    /// <summary>Artık var olmayan bir programı başlatan Run kaydı; Name değer adıdır.</summary>
    Startup,

    /// <summary>Programı artık olmayan servis; Name servis adıdır.</summary>
    Service,

    /// <summary>Kaldırılan programa ait yetim zamanlanmış görev; Name görev adıdır.</summary>
    ScheduledTask,

    /// <summary>Kaldırılan programa işaret eden kırık kısayol (.lnk).</summary>
    Shortcut,
}

public sealed record Leftover(string Path, bool IsRegistry, bool RequiresAdmin, LeftoverKind Kind = LeftoverKind.Folder, string? Name = null)
{
    /// <summary>Listede görünen metin.</summary>
    public string Display => Kind == LeftoverKind.Folder ? Path : $"{Name}   ({Path})";
}

public interface IAppInventory
{
    Task<IReadOnlyList<InstalledApp>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Kaldırıcıyı çalıştırır ve bitmesini bekler. Sessiz kaldırma mümkünse onu kullanır.</summary>
    Task<bool> UninstallAsync(InstalledApp app, bool quiet, CancellationToken cancellationToken = default);

    /// <summary>Kaldırılmış bir programın arkasında kalanlar (sadece tam ad eşleşmesi).</summary>
    IReadOnlyList<Leftover> FindLeftovers(InstalledApp app);

    /// <summary>Klasörler Geri Dönüşüm Kutusu'na gider, registry anahtarları silinir.</summary>
    Task<bool> RemoveLeftoversAsync(InstalledApp app, IReadOnlyList<Leftover> leftovers, CancellationToken cancellationToken = default);

    /// <summary>Programı silmeden yalnızca kullanıcı veri/önbellek klasörlerini (AppData) Geri Dönüşüm Kutusu'na taşır (App Reset).</summary>
    int ResetAppData(InstalledApp app) => 0;

    /// <summary>Güncellenebilir paketler; winget yoksa ya da çalışmadıysa null (boş liste "hepsi güncel" demektir).</summary>
    Task<IReadOnlyList<AppUpdate>?> ListUpdatesAsync(CancellationToken cancellationToken = default);

    /// <summary>winget'in kurulu saydığı paket kimlikleri; winget çalışmazsa null.</summary>
    Task<IReadOnlySet<string>?> ListInstalledIdsAsync(CancellationToken cancellationToken = default);

    /// <summary>winget deposunda canlı uygulama arar.</summary>
    Task<IReadOnlyList<WingetSearchResult>?> SearchWingetAsync(string query, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WingetSearchResult>?>([]);

    Task<bool> InstallAsync(string wingetId, Action<string> output, CancellationToken cancellationToken = default);

    /// <summary>Tek bir paketi (id) ya da hepsini (id null) günceller.</summary>
    Task<bool> UpgradeAsync(string? id, Action<string> output, CancellationToken cancellationToken = default);

    /// <summary>Belirli bir kaynaktaki (winget, scoop, choco, pip, npm) güncellemeyi uygular.</summary>
    Task<bool> UpgradeAsync(AppUpdate update, Action<string> output, CancellationToken cancellationToken = default) =>
        UpgradeAsync(update.Id, output, cancellationToken);
}
