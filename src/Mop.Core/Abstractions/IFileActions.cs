namespace Mop.Core.Abstractions;

/// <summary>Dosya yöneticisi işlemleri; disk analizi ve kopya dosyalar kullanır.</summary>
public interface IFileActions
{
    /// <summary>Dosyayı ya da klasörü dosya yöneticisinde seçili olarak gösterir.</summary>
    void Reveal(string path);

    /// <summary>Kalıcı silmez: Geri Dönüşüm Kutusu'na taşır. Başarılıysa true.</summary>
    bool MoveToRecycleBin(IReadOnlyList<string> paths);
}
