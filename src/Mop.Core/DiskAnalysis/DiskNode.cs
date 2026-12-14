namespace Mop.Core.DiskAnalysis;

/// <summary>Bir klasördeki dosya; milyonlarca dosyada bellek şişmesin diye struct.</summary>
public readonly record struct DiskFile(string Name, long Size);

/// <summary>Taranan klasör. Dosyalar kompakt dizi olarak tutulur, alt klasörler düğüm olarak.</summary>
public sealed class DiskNode(string name, DiskNode? parent)
{
    public string Name { get; } = name;
    public DiskNode? Parent { get; } = parent;
    public List<DiskNode> Directories { get; } = [];
    public DiskFile[] Files { get; set; } = [];

    /// <summary>Bu klasör ve altındakilerin toplam boyutu (tarama bitince hesaplanır).</summary>
    public long Size { get; private set; }

    public long FileCount { get; private set; }

    /// <summary>Okunamayan klasör (yetki yok); gerçek boyut daha büyük olabilir.</summary>
    public bool AccessDenied { get; set; }

    public string FullPath => Parent is null ? Name : Path.Combine(Parent.FullPath, Name);

    /// <summary>Alt düğümlerden yukarı doğru boyut ve dosya sayısını toplar.</summary>
    internal void Aggregate()
    {
        var size = 0L;
        var count = (long)Files.Length;
        foreach (var file in Files)
            size += file.Size;
        foreach (var directory in Directories)
        {
            directory.Aggregate();
            size += directory.Size;
            count += directory.FileCount;
        }
        Size = size;
        FileCount = count;
    }
}
