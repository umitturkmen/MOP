namespace Mop.Core.Abstractions;

/// <summary>Bir dosyayı açık tutan süreç. StartTime, kimlik yeniden kullanılırsa yanlış süreci kapatmamak için.</summary>
public sealed record LockingProcess(int Id, long StartTime, string Name, string? Service, bool CanEnd);

/// <summary>Dosya yöneticisi işlemleri; disk analizi ve kopya dosyalar kullanır.</summary>
public interface IFileActions
{
    /// <summary>Dosyayı ya da klasörü dosya yöneticisinde seçili olarak gösterir.</summary>
    void Reveal(string path);

    /// <summary>Kalıcı silmez: Geri Dönüşüm Kutusu'na taşır. Başarılıysa true.</summary>
    bool MoveToRecycleBin(IReadOnlyList<string> paths);

    /// <summary>Dosyayı kullanan süreçler ("bu dosya başka bir programda açık"); sorgulanamazsa null.</summary>
    IReadOnlyList<LockingProcess>? WhoIsUsing(string path);

    /// <summary>Süreci kapatır; aynı kimlikle başka bir süreç başlamışsa dokunmaz.</summary>
    bool EndProcess(LockingProcess process);

    /// <summary>
    /// Kopyayı, korunan dosyaya giden bir hardlink ile değiştirir (aynı sürücüde, içerik aynı olmalı).
    /// Disk alanı bir kez kullanılır; ama dosyalardan biri değişirse ikisi de değişir.
    /// </summary>
    bool ReplaceWithHardLink(string keep, string duplicate);

    /// <summary>Güvenli silme: içerik rastgele veriyle ezilir, sonra silinir. Silinen dosya sayısı.</summary>
    int Shred(IReadOnlyList<string> paths);

    /// <summary>Klasörü NTFS ile sıkıştırır ya da sıkıştırmayı açar (compact.exe); çıktı satır satır bildirilir.</summary>
    Task<bool> CompressFolderAsync(string folder, bool compress, Action<string> output, CancellationToken cancellationToken = default);
}
