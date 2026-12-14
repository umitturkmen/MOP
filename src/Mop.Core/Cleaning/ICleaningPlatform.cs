namespace Mop.Core.Cleaning;

/// <summary>Temizlik motorunun platforma özgü ihtiyaçları (Windows'ta registry, Geri Dönüşüm Kutusu vb.).</summary>
public interface ICleaningPlatform
{
    /// <summary>CleanerML'deki os değeri: "windows", "linux" veya "macos".</summary>
    string OsName { get; }

    bool CaseInsensitivePaths { get; }

    PathExpander Expander { get; }

    PathGuard Guard { get; }

    /// <summary>Bu yol silinmek için yönetici yetkisi ister mi (ör. C:\Windows altı).</summary>
    bool RequiresAdmin(string path);

    bool RegistryRequiresAdmin(string key);

    bool RegistryExists(string key, string? valueName);

    /// <summary>Değeri ya da (valueName boşsa) anahtarı alt anahtarlarıyla siler.</summary>
    bool DeleteRegistry(string key, string? valueName);

    /// <summary>Özel komutun (ör. mop.recyclebin) boyutu ve öğe sayısı; desteklenmiyorsa null.</summary>
    (long Bytes, long Items)? ScanSpecial(string command);

    bool RunSpecial(string command);
}
