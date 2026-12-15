namespace Mop.Core.Repair;

public enum RepairCategory
{
    /// <summary>Belirtiye göre: "İnternet yok", "Ses yok" gibi, ilgili onarımları bir arada çalıştırır.</summary>
    Troubleshoot,
    System,
    Network,
    Updates,
    Apps,
    Caches,
    Space,
    Security,
}

public enum OutputEncoding
{
    /// <summary>Konsol programlarının varsayılanı (Türkçe Windows'ta 857).</summary>
    Oem,

    /// <summary>sfc.exe gibi UTF-16 yazan programlar.</summary>
    Utf16,
}

/// <summary>Tek bir komut: program ve argümanları. Başarısızlığı görevi durdurmayabilir.</summary>
public sealed record RepairStep(
    string FileName,
    IReadOnlyList<string> Arguments,
    bool ContinueOnError = false,
    OutputEncoding Encoding = OutputEncoding.Oem);

/// <summary>Kullanıcının çalıştırdığı onarım: sıralı adımlar. Hidden görevler başka sayfalardan çalıştırılır.</summary>
public sealed record RepairTask(
    string Id,
    RepairCategory Category,
    IReadOnlyList<RepairStep> Steps,
    bool RequiresAdmin = true,
    bool NeedsRestart = false,
    bool Disruptive = false,
    bool Hidden = false);

public enum TweakState
{
    /// <summary>Windows varsayılanında.</summary>
    Default,

    /// <summary>Bir "optimizasyon" aracı değiştirmiş.</summary>
    Changed,

    /// <summary>Normal kullanıcı yetkisiyle okunamıyor.</summary>
    Unknown,
}

/// <summary>
/// RepairBadTweaks'in kontrolleri: zararlı ya da etkisiz "hızlandırma" ayarlarını bulur ve
/// Windows varsayılanına döndürür.
/// </summary>
public sealed record TweakCheck(string Id, Func<TweakState> Detect, IReadOnlyList<RepairStep> Fix, bool NeedsRestart = true);
