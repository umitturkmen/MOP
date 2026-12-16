using System.Runtime.InteropServices;
using Microsoft.Win32;
using Mop.Core;
using Mop.Core.Cleaning;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

public sealed partial class WindowsCleaningPlatform : ICleaningPlatform
{
    private const string RecycleBinCommand = "mop.recyclebin";
    private const string ClipboardCommand = "mop.clipboard";

    private readonly string _profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private readonly string _windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    private readonly string[] _userRoots;

    public WindowsCleaningPlatform(Mop.Core.Settings.AppSettings? settings = null)
    {
        _userRoots = new[]
            {
                _profile,
                Path.GetTempPath(),
                Environment.GetEnvironmentVariable("TEMP"),
                Environment.GetEnvironmentVariable("TMP"),
            }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.GetFullPath(p!).TrimEnd('\\'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Expander = new PathExpander(BuildVariables(), caseInsensitive: true);
        Guard = new PathGuard(ProtectedExact(), ProtectedTrees(), caseInsensitive: true);
        Guard.SetUserExclusions(settings?.Exclusions ?? []);
        Guard.SetKeepCookies(settings?.KeepCookies ?? []);
    }

    public string OsName => "windows";

    public bool CaseInsensitivePaths => true;

    public PathExpander Expander { get; }

    public PathGuard Guard { get; }

    /// <summary>Kullanıcı profilinin ve kullanıcı Temp klasörünün dışındaki her yer (C:\Windows, ProgramData, Program Files…) yetki ister.</summary>
    public bool RequiresAdmin(string path) =>
        Path.IsPathFullyQualified(path) && !_userRoots.Any(root => IsUnder(path, root));

    public bool RegistryRequiresAdmin(string key) =>
        key.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase) || key.StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase);

    public bool RegistryExists(string key, string? valueName)
    {
        try
        {
            using var opened = OpenKey(key, writable: false);
            return opened is not null && (valueName is null || opened.GetValueNames().Contains(valueName, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return false;
        }
    }

    public bool DeleteRegistry(string key, string? valueName)
    {
        try
        {
            if (valueName is not null)
            {
                using var opened = OpenKey(key, writable: true);
                opened?.DeleteValue(valueName, throwOnMissingValue: false);
                return true;
            }

            // Bir anahtarın tamamını silmek için en az Hive\Software\Uygulama derinliği şart.
            var (hive, subKey) = Split(key);
            if (hive is null || subKey.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length < 3)
                return false;
            var parentPath = subKey[..subKey.LastIndexOf('\\')];
            var leaf = subKey[(subKey.LastIndexOf('\\') + 1)..];
            using var root = RegistryKey.OpenBaseKey(hive.Value, RegistryView.Registry64);
            using var parent = root.OpenSubKey(parentPath, writable: true);
            parent?.DeleteSubKeyTree(leaf, throwOnMissingSubKey: false);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException)
        {
            Log.Warn($"Registry delete failed for {key} [{valueName}]: {ex.Message}");
            return false;
        }
    }

    public (long Bytes, long Items)? ScanSpecial(string command)
    {
        if (command == ClipboardCommand)
            return (0, CountClipboardFormats() > 0 ? 1 : 0);
        if (command != RecycleBinCommand)
            return null;
        var info = new ShQueryRbInfo { Size = Marshal.SizeOf<ShQueryRbInfo>() };
        return SHQueryRecycleBinW(null, ref info) == 0 ? (info.Bytes, info.Items) : (0, 0);
    }

    public bool RunSpecial(string command)
    {
        if (command == ClipboardCommand)
        {
            if (!OpenClipboard(IntPtr.Zero))
                return false;
            try
            {
                return EmptyClipboard();
            }
            finally
            {
                CloseClipboard();
            }
        }
        if (command != RecycleBinCommand)
            return false;
        const uint NoConfirmation = 0x1, NoProgressUi = 0x2, NoSound = 0x4;
        var result = SHEmptyRecycleBinW(IntPtr.Zero, null, NoConfirmation | NoProgressUi | NoSound);
        return result == 0 || result == unchecked((int)0x8000FFFF); // E_UNEXPECTED: zaten boş
    }

    private Dictionary<string, IReadOnlyList<string>> BuildVariables()
    {
        string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        IReadOnlyList<string> Distinct(params string?[] values) =>
            values.Where(v => !string.IsNullOrEmpty(v)).Select(v => v!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var system32 = Folder(Environment.SpecialFolder.System);
        var sysWow64 = Folder(Environment.SpecialFolder.SystemX86);

        // BleachBit'in Windows'ta tanımladığı ek değişkenler.
        return new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["CommonAppData"] = Distinct(Folder(Environment.SpecialFolder.CommonApplicationData)),
            ["Documents"] = Distinct(Folder(Environment.SpecialFolder.MyDocuments)),
            ["LocalAppData"] = Distinct(Folder(Environment.SpecialFolder.LocalApplicationData)),
            ["LocalAppDataLow"] = Distinct(Path.Combine(_profile, "AppData", "LocalLow")),
            ["Music"] = Distinct(Folder(Environment.SpecialFolder.MyMusic)),
            ["Pictures"] = Distinct(Folder(Environment.SpecialFolder.MyPictures)),
            ["Temp"] = Distinct(Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\')),
            ["Video"] = Distinct(Folder(Environment.SpecialFolder.MyVideos)),
            ["WindowsSystem"] = Distinct(system32, sysWow64 == system32 ? null : sysWow64),
            ["ProgramFiles"] = Distinct(Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramW6432")),
            ["CommonProgramFiles"] = Distinct(Environment.GetEnvironmentVariable("CommonProgramFiles"), Environment.GetEnvironmentVariable("CommonProgramW6432")),
        };
    }

    private IEnumerable<string> ProtectedExact()
    {
        string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        return
        [
            _windows,
            Folder(Environment.SpecialFolder.System),
            Folder(Environment.SpecialFolder.SystemX86),
            Folder(Environment.SpecialFolder.ProgramFiles),
            Folder(Environment.SpecialFolder.ProgramFilesX86),
            Folder(Environment.SpecialFolder.CommonApplicationData),
            Path.GetDirectoryName(_profile) ?? "",
            _profile,
            Folder(Environment.SpecialFolder.ApplicationData),
            Folder(Environment.SpecialFolder.LocalApplicationData),
            Path.Combine(_profile, "AppData"),
            Path.Combine(_profile, "AppData", "LocalLow"),
            Path.GetTempPath(),
            Path.Combine(_windows, "Temp"),
            Path.Combine(_windows, "SoftwareDistribution"),
            Path.Combine(_windows, "Logs"),
        ];
    }

    private IEnumerable<string> ProtectedTrees()
    {
        string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        return
        [
            // Kişisel dosyalar: hiçbir temizleyici buralara dokunamaz.
            Folder(Environment.SpecialFolder.MyDocuments),
            Folder(Environment.SpecialFolder.Desktop),
            Folder(Environment.SpecialFolder.MyPictures),
            Folder(Environment.SpecialFolder.MyMusic),
            Folder(Environment.SpecialFolder.MyVideos),
            Folder(Environment.SpecialFolder.Favorites),
            Path.Combine(_profile, "Downloads"),
            Environment.GetEnvironmentVariable("OneDrive") ?? "",
            Environment.GetEnvironmentVariable("OneDriveConsumer") ?? "",
            Environment.GetEnvironmentVariable("OneDriveCommercial") ?? "",
            // Windows'un çalışması için gereken yerler.
            Path.Combine(_windows, "WinSxS"),
            Path.Combine(_windows, "Installer"),
            Path.Combine(_windows, "Boot"),
            Path.Combine(_windows, "System32", "config"),
            Path.Combine(_windows, "System32", "drivers"),
            Path.Combine(_windows, "System32", "DriverStore"),
            // MOP'un kendi ayarları ve logları.
            AppPaths.DataDir,
        ];
    }

    private static bool IsUnder(string path, string folder)
    {
        var cleanPath = path.TrimEnd('\\');
        var cleanFolder = folder.TrimEnd('\\');
        return cleanPath.Equals(cleanFolder, StringComparison.OrdinalIgnoreCase)
            || cleanPath.StartsWith(cleanFolder + "\\", StringComparison.OrdinalIgnoreCase);
    }

    private static RegistryKey? OpenKey(string key, bool writable)
    {
        var (hive, subKey) = Split(key);
        if (hive is null)
            return null;
        using var root = RegistryKey.OpenBaseKey(hive.Value, RegistryView.Registry64);
        return root.OpenSubKey(subKey, writable);
    }

    private static (RegistryHive? Hive, string SubKey) Split(string key)
    {
        var separator = key.IndexOf('\\');
        var hiveName = separator < 0 ? key : key[..separator];
        var subKey = separator < 0 ? "" : key[(separator + 1)..].TrimEnd('\\');
        RegistryHive? hive = hiveName.ToUpperInvariant() switch
        {
            "HKCU" or "HKEY_CURRENT_USER" => RegistryHive.CurrentUser,
            "HKLM" or "HKEY_LOCAL_MACHINE" => RegistryHive.LocalMachine,
            "HKCR" or "HKEY_CLASSES_ROOT" => RegistryHive.ClassesRoot,
            "HKU" or "HKEY_USERS" => RegistryHive.Users,
            _ => null,
        };
        return (hive, subKey);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShQueryRbInfo
    {
        public int Size;
        public long Bytes;
        public long Items;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHQueryRecycleBinW(string? rootPath, ref ShQueryRbInfo info);

    [LibraryImport("user32.dll")]
    private static partial int CountClipboardFormats();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(IntPtr owner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHEmptyRecycleBinW(IntPtr hwnd, string? rootPath, uint flags);
}
