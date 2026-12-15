using System.IO.Compression;

namespace Mop.Core.DiskAnalysis;

public enum FileIssueKind
{
    BrokenFile,
    WrongExtension,
    BadFileName,
    HasExif,
}

public sealed record FileHealthIssue(string Path, FileIssueKind Kind, string Detail, string? SuggestedExtension = null);

/// <summary>
/// Taranan dosyalarda bozuk resim/arşivleri, başlık baytlarına göre yanlış uzantıları,
/// sorunlu dosya adlarını ve JPEG EXIF/konum meta verilerini bulur.
/// </summary>
public static class FileHealthAnalyzer
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private sealed record MagicSignature(string Name, string PrimaryExtension, HashSet<string> AllowedExtensions, Func<ReadOnlySpan<byte>, bool> Match);

    private static readonly MagicSignature[] Signatures =
    [
        new("JPEG", ".jpg", new([".jpg", ".jpeg", ".jfif", ".jpe"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF),
        new("PNG", ".png", new([".png"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A),
        new("GIF", ".gif", new([".gif"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8' && (b[4] == '7' || b[4] == '9') && b[5] == 'a'),
        new("WebP", ".webp", new([".webp"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P'),
        new("PDF", ".pdf", new([".pdf"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 5 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F' && b[4] == '-'),
        new("ZIP", ".zip", new([".zip", ".docx", ".xlsx", ".pptx", ".jar", ".apk", ".epub", ".odt", ".ods", ".odp", ".nupkg", ".vsix", ".cbz", ".xpi", ".whl", ".mopscan"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 4 && b[0] == 0x50 && b[1] == 0x4B && ((b[2] == 0x03 && b[3] == 0x04) || (b[2] == 0x05 && b[3] == 0x06))),
        new("7z", ".7z", new([".7z"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 6 && b[0] == 0x37 && b[1] == 0x7A && b[2] == 0xBC && b[3] == 0xAF && b[4] == 0x27 && b[5] == 0x1C),
        new("RAR", ".rar", new([".rar", ".cbr"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 6 && b[0] == 0x52 && b[1] == 0x61 && b[2] == 0x72 && b[3] == 0x21 && b[4] == 0x1A && b[5] == 0x07),
        new("GZIP", ".gz", new([".gz", ".tgz", ".svgz"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 2 && b[0] == 0x1F && b[1] == 0x8B),
        new("FLAC", ".flac", new([".flac"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 4 && b[0] == 'f' && b[1] == 'L' && b[2] == 'a' && b[3] == 'C'),
        new("OGG", ".ogg", new([".ogg", ".oga", ".ogv", ".opus"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 4 && b[0] == 'O' && b[1] == 'g' && b[2] == 'g' && b[3] == 'S'),
        new("SQLite", ".sqlite", new([".sqlite", ".sqlite3", ".db", ".db3", ".s3db"], StringComparer.OrdinalIgnoreCase),
            b => b.Length >= 16 && b[0] == 'S' && b[1] == 'Q' && b[2] == 'L' && b[3] == 'i' && b[4] == 't' && b[5] == 'e' && b[6] == ' ' && b[7] == 'f'),
    ];

    public static IReadOnlyList<FileHealthIssue> AnalyzeTree(DiskNode root, int maxIssues = 500, CancellationToken cancellationToken = default)
    {
        var issues = new List<FileHealthIssue>();
        foreach (var file in DiskQueries.AllFiles(root))
        {
            if (cancellationToken.IsCancellationRequested || issues.Count >= maxIssues)
                break;

            var nameIssue = CheckFileName(file.Path);
            if (nameIssue is not null)
                issues.Add(nameIssue);

            if (file.Size == 0)
                continue;

            var ext = Path.GetExtension(file.Path);
            var contentIssue = InspectContent(file.Path, ext);
            if (contentIssue is not null)
                issues.Add(contentIssue);

            if ((ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                && issues.Count < maxIssues
                && ExifStripper.HasMetadata(file.Path))
            {
                issues.Add(new FileHealthIssue(file.Path, FileIssueKind.HasExif, "EXIF / GPS / XMP"));
            }
        }
        return issues;
    }

    public static FileHealthIssue? CheckFileName(string fullPath)
    {
        if (fullPath.Length >= 250)
            return new FileHealthIssue(fullPath, FileIssueKind.BadFileName, $"{fullPath.Length} chars (>= 250)");

        var name = Path.GetFileName(fullPath);
        if (string.IsNullOrEmpty(name))
            return null;

        if (name.StartsWith(' ') || name.EndsWith(' ') || name.EndsWith('.'))
            return new FileHealthIssue(fullPath, FileIssueKind.BadFileName, "Leading/trailing space or dot");

        if (name.Contains("  ", StringComparison.Ordinal))
            return new FileHealthIssue(fullPath, FileIssueKind.BadFileName, "Repeated spaces");

        var stem = Path.GetFileNameWithoutExtension(name);
        if (ReservedNames.Contains(stem))
            return new FileHealthIssue(fullPath, FileIssueKind.BadFileName, $"Reserved name ({stem})");

        foreach (var ch in name)
        {
            if (char.IsControl(ch))
                return new FileHealthIssue(fullPath, FileIssueKind.BadFileName, "Control character");
        }

        return null;
    }

    public static FileHealthIssue? InspectContent(string path, string extension)
    {
        byte[] header = new byte[16];
        int read;
        long length;
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            length = fs.Length;
            read = fs.Read(header, 0, header.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (read < 2)
            return null;

        var span = header.AsSpan(0, read);
        MagicSignature? detected = null;
        foreach (var sig in Signatures)
        {
            if (sig.Match(span))
            {
                detected = sig;
                break;
            }
        }

        // Yanlış uzantı kontrolü (dosyanın zaten bir uzantısı varsa).
        if (detected is not null && !string.IsNullOrEmpty(extension) && !detected.AllowedExtensions.Contains(extension))
            return new FileHealthIssue(path, FileIssueKind.WrongExtension, $"{extension} → {detected.PrimaryExtension} ({detected.Name})", detected.PrimaryExtension);

        // Bozuk dosya kontrolü (bilinen resim, PDF ve ZIP uzantıları için).
        var extLower = extension.ToLowerInvariant();
        if (extLower is ".jpg" or ".jpeg")
        {
            if (read < 3 || header[0] != 0xFF || header[1] != 0xD8 || header[2] != 0xFF)
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Invalid JPEG header");
        }
        else if (extLower == ".png")
        {
            if (read < 8 || !(header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47))
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Invalid PNG header");
            if (length < 24 || !EndsWithPngIend(path))
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Truncated PNG (missing IEND)");
        }
        else if (extLower == ".gif")
        {
            if (read < 6 || !(header[0] == 'G' && header[1] == 'I' && header[2] == 'F' && header[3] == '8'))
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Invalid GIF header");
        }
        else if (extLower == ".pdf")
        {
            if (read < 5 || !(header[0] == '%' && header[1] == 'P' && header[2] == 'D' && header[3] == 'F' && header[4] == '-'))
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Invalid PDF header");
        }
        else if (extLower == ".zip")
        {
            if (!IsValidZip(path))
                return new FileHealthIssue(path, FileIssueKind.BrokenFile, "Corrupt ZIP archive");
        }

        return null;
    }

    private static bool EndsWithPngIend(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 12)
                return false;
            fs.Seek(-Math.Min(64, fs.Length), SeekOrigin.End);
            var tail = new byte[64];
            var n = fs.Read(tail, 0, tail.Length);
            for (var i = 0; i <= n - 4; i++)
            {
                if (tail[i] == (byte)'I' && tail[i + 1] == (byte)'E' && tail[i + 2] == (byte)'N' && tail[i + 3] == (byte)'D')
                    return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool IsValidZip(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            _ = zip.Entries.Count;
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
