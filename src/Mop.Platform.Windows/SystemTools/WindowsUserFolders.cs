using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Mop.Core.Logging;
using Mop.Core.SystemTools;

namespace Mop.Platform.Windows.SystemTools;

/// <summary>
/// Windows Known Folders (Masaüstü, Belgeler, İndirilenler, Resimler, Müzik, Videolar) yerini
/// resmi SHSetKnownFolderPath API'si ile değiştirir ve varsayılan uygulamaları listeler.
/// </summary>
public sealed partial class WindowsUserFolders : IUserFoldersManager
{
    private static readonly (UserFolderKind Kind, Guid KnownFolderId, string DefaultSubfolder)[] Folders =
    [
        (UserFolderKind.Desktop, new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"), "Desktop"),
        (UserFolderKind.Documents, new("FDD39AD0-238F-46AF-ADB4-6C85480369C7"), "Documents"),
        (UserFolderKind.Downloads, new("374DE290-123F-4565-9164-39C4925E467B"), "Downloads"),
        (UserFolderKind.Pictures, new("33E28130-4E1E-4676-835A-98395C3BC3BB"), "Pictures"),
        (UserFolderKind.Music, new("4BD8D571-6D19-48D3-BE97-422220080E43"), "Music"),
        (UserFolderKind.Videos, new("18989B1D-99B5-455B-841C-AB7C74E4DDFC"), "Videos"),
    ];

    private static readonly (string Key, bool IsProtocol)[] DefaultTargets =
    [
        ("http", true),
        ("mailto", true),
        (".pdf", false),
        (".jpg", false),
        (".mp4", false),
        (".mp3", false),
        (".txt", false),
    ];

    public IReadOnlyList<UserFolderInfo> ListFolders()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var list = new List<UserFolderInfo>(Folders.Length);
        foreach (var (kind, id, sub) in Folders)
        {
            var defaultPath = Path.Combine(profile, sub);
            var current = GetKnownFolderPath(id) ?? defaultPath;
            var relocated = !string.Equals(current.TrimEnd('\\'), defaultPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            list.Add(new UserFolderInfo(kind, current, defaultPath, relocated));
        }
        return list;
    }

    public Task<(bool Ok, string? ErrorKey)> MoveFolderAsync(UserFolderKind kind, string targetPath, bool moveFiles, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var entry = Folders.First(f => f.Kind == kind);
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var current = GetKnownFolderPath(entry.KnownFolderId) ?? Path.Combine(profile, entry.DefaultSubfolder);

            var error = UserFolderPolicy.ValidateTarget(current, targetPath);
            if (error is not null)
                return (false, error);

            var fullTarget = Path.GetFullPath(targetPath).TrimEnd('\\');
            try
            {
                Directory.CreateDirectory(fullTarget);
                if (moveFiles && Directory.Exists(current))
                    CopyDirectoryContents(current, fullTarget, cancellationToken);

                var hr = SHSetKnownFolderPath(entry.KnownFolderId, 0, 0, fullTarget);
                if (hr != 0)
                {
                    Log.Warn($"SHSetKnownFolderPath({kind} -> {fullTarget}) failed with HRESULT 0x{hr:X8}.");
                    return (false, "folders.err.failed");
                }

                Log.Info($"User folder {kind} relocated: {current} -> {fullTarget}");
                return (true, (string?)null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                Log.Error($"Relocating user folder {kind} failed.", ex);
                return (false, "folders.err.failed");
            }
        }, cancellationToken);

    public Task<bool> RestoreDefaultAsync(UserFolderKind kind, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var entry = Folders.First(f => f.Kind == kind);
            var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), entry.DefaultSubfolder);
            Directory.CreateDirectory(defaultPath);
            var hr = SHSetKnownFolderPath(entry.KnownFolderId, 0, 0, defaultPath);
            Log.Info($"User folder {kind} restored to {defaultPath}: HRESULT 0x{hr:X8}");
            return hr == 0;
        }, cancellationToken);

    public IReadOnlyList<DefaultAppInfo> ListDefaultApps()
    {
        var list = new List<DefaultAppInfo>();
        foreach (var (key, isProtocol) in DefaultTargets)
        {
            var regPath = isProtocol
                ? $@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\{key}\UserChoice"
                : $@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{key}\UserChoice";
            using var reg = Registry.CurrentUser.OpenSubKey(regPath, writable: false);
            var progId = reg?.GetValue("ProgId") as string;
            list.Add(new DefaultAppInfo(key, string.IsNullOrWhiteSpace(progId) ? "—" : progId));
        }
        return list;
    }

    public void OpenDefaultAppsSettings()
    {
        Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true })?.Dispose();
    }

    private static string? GetKnownFolderPath(Guid id)
    {
        var hr = SHGetKnownFolderPath(id, 0, 0, out var ptr);
        if (hr != 0 || ptr == 0)
            return null;
        try
        {
            return Marshal.PtrToStringUni(ptr);
        }
        finally
        {
            Marshal.FreeCoTaskMem(ptr);
        }
    }

    private static void CopyDirectoryContents(string source, string destination, CancellationToken ct)
    {
        foreach (var file in Directory.EnumerateFiles(source))
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(destination, Path.GetFileName(file));
            if (!File.Exists(dest))
                File.Copy(file, dest);
        }
        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            ct.ThrowIfCancellationRequested();
            var info = new DirectoryInfo(dir);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                continue;
            var destDir = Path.Combine(destination, info.Name);
            Directory.CreateDirectory(destDir);
            CopyDirectoryContents(dir, destDir, ct);
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, nint hToken, out nint ppszPath);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHSetKnownFolderPath(in Guid rfid, uint dwFlags, nint hToken, string pszPath);
}
