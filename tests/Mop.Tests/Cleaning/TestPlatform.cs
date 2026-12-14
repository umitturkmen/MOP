using System.Diagnostics;
using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

/// <summary>Registry'siz, sadece verilen ağaçları koruyan sahte platform.</summary>
internal sealed class TestPlatform(params string[] protectedTrees) : ICleaningPlatform
{
    public string OsName => "windows";
    public bool CaseInsensitivePaths => true;
    public PathExpander Expander { get; } = new(new Dictionary<string, IReadOnlyList<string>>(), caseInsensitive: true);
    public PathGuard Guard { get; } = new([], protectedTrees, caseInsensitive: true);
    public Func<string, bool> AdminPaths { get; set; } = _ => false;
    public bool RequiresAdmin(string path) => AdminPaths(path);
    public bool RegistryRequiresAdmin(string key) => false;
    public bool RegistryExists(string key, string? valueName) => false;
    public bool DeleteRegistry(string key, string? valueName) => false;
    public (long Bytes, long Items)? ScanSpecial(string command) => null;
    public bool RunSpecial(string command) => false;
}

/// <summary>Her test için geçici bir klasör; test bitince silinir.</summary>
internal sealed class Sandbox : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "mop-tests", Guid.NewGuid().ToString("N"));

    public Sandbox() => Directory.CreateDirectory(Root);

    public string File(string relative, int bytes = 10, DateTime? lastWrite = null)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllBytes(path, new byte[bytes]);
        if (lastWrite is { } time)
            System.IO.File.SetLastWriteTimeUtc(path, time);
        return path;
    }

    public string Dir(string relative) => Directory.CreateDirectory(Path.Combine(Root, relative)).FullName;

    /// <summary>Yönetici gerektirmeyen bir junction oluşturur.</summary>
    public void Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit();
        Assert.True(Directory.Exists(link), "junction could not be created");
    }

    public void Dispose()
    {
        // Junction'ları önce kaldır ki hedefleri silinmesin.
        foreach (var dir in Directory.EnumerateDirectories(Root, "*", SearchOption.AllDirectories).Reverse())
        {
            if (new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint))
                Directory.Delete(dir);
        }
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            System.IO.File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, recursive: true);
    }
}
