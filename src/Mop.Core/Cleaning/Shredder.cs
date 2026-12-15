using System.Security.Cryptography;
using Mop.Core.Logging;

namespace Mop.Core.Cleaning;

/// <summary>
/// Güvenli silme (BleachBit "shred"): dosyanın içeriği rastgele veriyle ezilir, adı rastgele yapılır, sonra silinir.
/// SSD'lerde disk denetleyicisi veriyi başka hücrelere yazabildiği için tam güvence vermez.
/// </summary>
public static class Shredder
{
    /// <returns>Silinen dosya sayısı; başarısız olanlar yerinde kalır.</returns>
    public static int Shred(IEnumerable<string> paths, PathGuard guard)
    {
        var count = 0;
        foreach (var path in paths)
        {
            if (!guard.CanDelete(path))
                continue;
            if (Directory.Exists(path) && !new DirectoryInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }).ToList())
                    count += ShredFile(file) ? 1 : 0;
                try
                {
                    Directory.Delete(path, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Log.Warn($"Folder '{path}' could not be removed after shredding: {ex.Message}");
                }
            }
            else if (File.Exists(path))
            {
                count += ShredFile(path) ? 1 : 0;
            }
        }
        return count;
    }

    internal static bool ShredFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Attributes.HasFlag(FileAttributes.ReadOnly))
                info.Attributes &= ~FileAttributes.ReadOnly;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough))
            {
                var buffer = new byte[1 << 20];
                for (var left = stream.Length; left > 0; left -= buffer.Length)
                {
                    RandomNumberGenerator.Fill(buffer);
                    stream.Write(buffer, 0, (int)Math.Min(buffer.Length, left));
                }
                stream.Flush(flushToDisk: true);
            }
            // Ad da iz bırakmasın.
            var renamed = Path.Combine(Path.GetDirectoryName(path)!, Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));
            File.Move(path, renamed);
            File.Delete(renamed);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"File '{path}' could not be shredded: {ex.Message}");
            return false;
        }
    }
}
