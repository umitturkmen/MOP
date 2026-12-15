using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mop.Core.DiskAnalysis;

/// <summary>
/// Benzer resimler (yerleşik dHash), aynı müzikler (yerleşik etiket/ad veya czkawka CLI)
/// ve benzer videolar (czkawka CLI yan süreç) için arama yardımcıları.
/// </summary>
public static partial class SimilarMediaFinder
{
    public static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif" };

    public static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".flac", ".ogg", ".opus", ".m4a", ".wav", ".aac", ".wma" };

    public static IReadOnlyList<SimilarMediaGroup> FindSimilarImages(
        DiskNode root,
        Func<string, byte[]?> loadGrayscale9x8,
        int maxDistance = 8,
        int maxImages = 3000,
        CancellationToken cancellationToken = default)
    {
        var hashed = new List<HashedImage>();
        foreach (var file in DiskQueries.AllFiles(root))
        {
            if (cancellationToken.IsCancellationRequested || hashed.Count >= maxImages)
                break;
            if (file.Size < 1024 || !ImageExtensions.Contains(Path.GetExtension(file.Path)))
                continue;
            var grid = loadGrayscale9x8(file.Path);
            if (grid is null || grid.Length < PerceptualHash.GridWidth * PerceptualHash.GridHeight)
                continue;
            hashed.Add(new HashedImage(file.Path, file.Size, PerceptualHash.ComputeDHash(grid)));
        }
        return PerceptualHash.GroupSimilar(hashed, maxDistance);
    }

    /// <summary>Aynı müzik parçalarını ID3v1 etiketi ya da normalleştirilmiş dosya adına göre gruplar.</summary>
    public static IReadOnlyList<SimilarMediaGroup> FindDuplicateMusicBuiltIn(
        DiskNode root,
        CancellationToken cancellationToken = default)
    {
        var groups = new Dictionary<string, List<(string Path, long Size)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in DiskQueries.AllFiles(root))
        {
            if (cancellationToken.IsCancellationRequested)
                break;
            if (file.Size == 0 || !AudioExtensions.Contains(Path.GetExtension(file.Path)))
                continue;
            var key = MusicIdentityKey(file.Path);
            if (string.IsNullOrWhiteSpace(key))
                continue;
            if (!groups.TryGetValue(key, out var list))
            {
                list = [];
                groups[key] = list;
            }
            list.Add((file.Path, file.Size));
        }

        return groups
            .Where(kv => kv.Value.Count >= 2)
            .OrderByDescending(kv => kv.Value.Count)
            .Select(kv => new SimilarMediaGroup(
                kv.Key,
                kv.Value.OrderByDescending(x => x.Size).Select(x => x.Path).ToList()))
            .ToList();
    }

    internal static string MusicIdentityKey(string path)
    {
        if (path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) && TryReadId3v1(path, out var title, out var artist))
            return $"{artist} - {title}";

        var stem = Path.GetFileNameWithoutExtension(path);
        // Başındaki parça numarasını (ör. "01 - ", "03. ") temizle.
        stem = LeadingTrackNumber().Replace(stem, "");
        stem = MultiWhitespace().Replace(stem.Replace('_', ' '), " ").Trim();
        return stem.ToLowerInvariant();
    }

    private static bool TryReadId3v1(string path, out string title, out string artist)
    {
        title = "";
        artist = "";
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < 128)
                return false;
            fs.Seek(-128, SeekOrigin.End);
            var tag = new byte[128];
            if (fs.Read(tag, 0, 128) != 128)
                return false;
            if (tag[0] != (byte)'T' || tag[1] != (byte)'A' || tag[2] != (byte)'G')
                return false;
            title = Encoding.Latin1.GetString(tag, 3, 30).Trim('\0', ' ');
            artist = Encoding.Latin1.GetString(tag, 33, 30).Trim('\0', ' ');
            return title.Length >= 2 && artist.Length >= 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>czkawka_cli'yi PATH veya MOP veri klasöründe arar.</summary>
    public static string? FindCzkawkaCli()
    {
        var local = Path.Combine(AppPaths.DataDir, "czkawka_cli.exe");
        if (File.Exists(local))
            return local;
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(dir, OperatingSystem.IsWindows() ? "czkawka_cli.exe" : "czkawka_cli");
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (ArgumentException)
            {
            }
        }
        return null;
    }

    /// <summary>czkawka_cli yan sürecini çalıştırıp (-C pretty json) benzer video veya müzik gruplarını döner.</summary>
    public static async Task<IReadOnlyList<SimilarMediaGroup>?> RunCzkawkaAsync(
        string czkawkaExe,
        string subCommand,
        string directory,
        CancellationToken cancellationToken = default)
    {
        if (subCommand is not ("video" or "music" or "image"))
            return null;

        var tempJson = Path.Combine(Path.GetTempPath(), $"mop-czkawka-{Guid.NewGuid():N}.json");
        try
        {
            var psi = new ProcessStartInfo(czkawkaExe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add(subCommand);
            psi.ArgumentList.Add("-d");
            psi.ArgumentList.Add(directory);
            psi.ArgumentList.Add("-C");
            psi.ArgumentList.Add(tempJson);

            using var process = Process.Start(psi);
            if (process is null)
                return null;
            await process.WaitForExitAsync(cancellationToken);
            if (!File.Exists(tempJson))
                return [];
            return ParseCzkawkaJson(await File.ReadAllTextAsync(tempJson, cancellationToken));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            return null;
        }
        finally
        {
            try { File.Delete(tempJson); } catch { }
        }
    }

    /// <summary>czkawka_cli JSON çıktı biçimini (array-of-arrays of {path, size}) ayrıştırır.</summary>
    public static IReadOnlyList<SimilarMediaGroup> ParseCzkawkaJson(string json)
    {
        var result = new List<SimilarMediaGroup>();
        if (string.IsNullOrWhiteSpace(json))
            return result;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return result;
            foreach (var groupEl in doc.RootElement.EnumerateArray())
            {
                if (groupEl.ValueKind != JsonValueKind.Array)
                    continue;
                var paths = new List<string>();
                foreach (var item in groupEl.EnumerateArray())
                {
                    if (item.TryGetProperty("path", out var p) && p.GetString() is { Length: > 0 } path)
                        paths.Add(path);
                }
                if (paths.Count >= 2)
                    result.Add(new SimilarMediaGroup(Path.GetFileName(paths[0]), paths));
            }
        }
        catch (JsonException)
        {
        }
        return result;
    }

    [GeneratedRegex(@"^\d{1,3}\s*[-._)]\s*")]
    private static partial Regex LeadingTrackNumber();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespace();
}
