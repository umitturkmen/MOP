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
}
