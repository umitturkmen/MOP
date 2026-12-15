using System.Diagnostics;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

public enum MoveResult
{
    Moved,
    InUse,
    NotAllowed,
    NoSpace,
    Failed,
}

/// <summary>
/// Bir program ya da oyun klasörünü başka bir sürücüye taşır ve eski yerine bir bağlantı (junction) bırakır;
/// program aynı yolu kullanmaya devam eder. Geri taşıma bağlantıyı kaldırıp klasörü yerine koyar.
/// </summary>
public static class FolderMover
{
    public static MoveResult Move(string source, string targetParent, Mop.Core.Cleaning.PathGuard guard)
    {
        source = Path.GetFullPath(source).TrimEnd('\\');
        targetParent = Path.GetFullPath(targetParent).TrimEnd('\\');
        var info = new DirectoryInfo(source);
        var target = Path.Combine(targetParent, info.Name);
        if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint) || !guard.CanDelete(source)
            || Path.GetPathRoot(source)!.Equals(source + "\\", StringComparison.OrdinalIgnoreCase)
            || targetParent.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase) || Directory.Exists(target) || File.Exists(target)
            || string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(targetParent), StringComparison.OrdinalIgnoreCase))
            return MoveResult.NotAllowed;

        var size = Files(source).Sum(f => new FileInfo(f).Length);
        if (new DriveInfo(Path.GetPathRoot(targetParent)!).AvailableFreeSpace < size + (256L << 20))
            return MoveResult.NoSpace;

        // Açık bir dosya varsa klasör yeniden adlandırılamaz: önce bunu dener, kopyalamaya ondan sonra geçilir.
        var parked = source + ".mop-moving";
        try
        {
            Directory.Move(source, parked);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex is UnauthorizedAccessException ? MoveResult.NotAllowed : MoveResult.InUse;
        }

        try
        {
            Copy(parked, target);
            if (Files(target).Sum(f => new FileInfo(f).Length) != size)
                throw new IOException("Copied size does not match.");
            if (!Junction(source, target))
                throw new IOException("Junction could not be created.");
            Directory.Delete(parked, recursive: true);
            Log.Info($"Moved '{source}' to '{target}' ({size} bytes) and left a junction.");
            return MoveResult.Moved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Moving '{source}' failed, restoring: {ex.Message}");
            if (Directory.Exists(source) && new DirectoryInfo(source).Attributes.HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(source);
            if (!Directory.Exists(source))
                Directory.Move(parked, source);
            if (Directory.Exists(target))
                Directory.Delete(target, recursive: true);
            return MoveResult.Failed;
        }
    }

    /// <summary>Bağlantıysa hedefini döndürür.</summary>
    public static string? JunctionTarget(string path)
    {
        var info = new DirectoryInfo(path);
        return info.Exists && info.Attributes.HasFlag(FileAttributes.ReparsePoint) ? info.LinkTarget : null;
    }

    /// <summary>MOP'un bıraktığı bağlantıyı kaldırıp klasörü eski yerine taşır.</summary>
    public static MoveResult MoveBack(string junction)
    {
        if (JunctionTarget(junction) is not { } target || !Directory.Exists(target))
            return MoveResult.NotAllowed;
        var size = Files(target).Sum(f => new FileInfo(f).Length);
        if (new DriveInfo(Path.GetPathRoot(junction)!).AvailableFreeSpace < size + (256L << 20))
            return MoveResult.NoSpace;
        var parked = target + ".mop-moving";
        try
        {
            Directory.Move(target, parked);
        }
        catch (IOException)
        {
            return MoveResult.InUse;
        }
        try
        {
            Directory.Delete(junction); // Sadece bağlantı silinir, hedefe dokunmaz.
            Copy(parked, junction);
            Directory.Delete(parked, recursive: true);
            return MoveResult.Moved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Moving back '{junction}' failed: {ex.Message}");
            if (Directory.Exists(junction) && !new DirectoryInfo(junction).Attributes.HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(junction, recursive: true);
            Directory.Move(parked, target);
            if (!Directory.Exists(junction))
                Junction(junction, target);
            return MoveResult.Failed;
        }
    }

    private static IEnumerable<string> Files(string folder) =>
        Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint });

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var directory in Directory.EnumerateDirectories(from, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, directory)));
        foreach (var file in Files(from))
        {
            var destination = Path.Combine(to, Path.GetRelativePath(from, file));
            File.Copy(file, destination);
            File.SetAttributes(destination, File.GetAttributes(file));
            File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(file));
        }
    }

    /// <summary>Junction yönetici yetkisi istemez (sembolik bağlantının aksine).</summary>
    private static bool Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "mklink", "/J", link, target])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 && Directory.Exists(link);
    }
}
