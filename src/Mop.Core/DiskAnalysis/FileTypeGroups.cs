namespace Mop.Core.DiskAnalysis;

/// <summary>Dosya uzantılarının türlere ayrılması (treemap renkleri ve açıklama bunu kullanır).</summary>
public static class FileTypeGroups
{
    public static readonly IReadOnlyList<(string Key, string[] Extensions)> All =
    [
        ("video", [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".flv"]),
        ("image", [".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".raw", ".cr2", ".nef", ".psd", ".tif", ".tiff", ".svg"]),
        ("audio", [".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".wma", ".opus"]),
        ("archive", [".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".img", ".vhd", ".vhdx", ".cab", ".xz", ".bz2", ".zst"]),
        ("document", [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".odt", ".epub", ".csv"]),
        ("program", [".exe", ".dll", ".sys", ".msi", ".msix", ".appx", ".so", ".pak", ".bin", ".dat", ".db", ".jar", ".apk",
            ".rpf", ".cas", ".vpk", ".bundle", ".uasset", ".ucas", ".utoc", ".assets", ".resource", ".forge"]),
        ("code", [".cs", ".js", ".ts", ".py", ".java", ".kt", ".dart", ".cpp", ".h", ".rs", ".go", ".json", ".xml", ".html", ".css", ".pdb", ".obj", ".lib"]),
    ];

    private static readonly Dictionary<string, string> ByExtension = All
        .SelectMany(g => g.Extensions.Select(e => (e, g.Key)))
        .ToDictionary(x => x.e, x => x.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Dosyanın tür anahtarı; bilinmiyorsa "other".</summary>
    public static string Of(string fileName) =>
        ByExtension.TryGetValue(Path.GetExtension(fileName), out var key) ? key : "other";
}
