using Microsoft.Win32;
using Mop.Core.Logging;
using Mop.Core.Startup;

namespace Mop.Platform.Windows.Startup;

/// <summary>
/// Çalıştır komutları (App Paths) ve masaüstü arka planı menü öğeleri. MOP'un eklediği kayıtlar "MOP" değeriyle
/// işaretlenir; başka programların kayıtları listelenmez ve silinmez.
/// </summary>
public sealed class WindowsUserShortcuts : IUserShortcuts
{
    private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths";
    private const string Background = @"Software\Classes\Directory\Background\shell";
    private const string Marker = "MOP";
    private const string VerbPrefix = "MOP.";

    public IReadOnlyList<UserShortcut> List()
    {
        var list = new List<UserShortcut>();
        using (var paths = Registry.CurrentUser.OpenSubKey(AppPaths))
        {
            foreach (var name in paths?.GetSubKeyNames() ?? [])
            {
                using var key = paths!.OpenSubKey(name);
                if (key?.GetValue(Marker) is not null && key.GetValue(null) is string target)
                    list.Add(new UserShortcut(Path.GetFileNameWithoutExtension(name), target, IsRunCommand: true));
            }
        }
        using (var shell = Registry.CurrentUser.OpenSubKey(Background))
        {
            foreach (var name in shell?.GetSubKeyNames().Where(n => n.StartsWith(VerbPrefix, StringComparison.Ordinal)) ?? [])
            {
                using var key = shell!.OpenSubKey(name);
                using var command = key?.OpenSubKey("command");
                if (key?.GetValue(Marker) is not null && command?.GetValue(null) is string line)
                    list.Add(new UserShortcut(key.GetValue("MUIVerb") as string ?? name[VerbPrefix.Length..], line.Trim('"'), IsRunCommand: false));
            }
        }
        return list;
    }

    /// <summary>Ad sadece harf, rakam, boşluk, nokta, tire ve alt çizgi içerebilir; hedef var olan bir dosya olmalı.</summary>
    public static bool IsValid(UserShortcut shortcut) =>
        shortcut.Name.Trim().Length is > 0 and <= 40
        && shortcut.Name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '.' or '-' or '_')
        && (!shortcut.IsRunCommand || !shortcut.Name.Contains(' '))
        && Path.IsPathFullyQualified(shortcut.Target) && File.Exists(shortcut.Target);

    public bool Add(UserShortcut shortcut)
    {
        if (!IsValid(shortcut))
            return false;
        var name = shortcut.Name.Trim();
        try
        {
            if (shortcut.IsRunCommand)
            {
                using var key = Registry.CurrentUser.CreateSubKey($@"{AppPaths}\{name}.exe");
                // Başka bir programın kaydının üzerine yazılmaz.
                if (key.GetValue(null) is not null && key.GetValue(Marker) is null)
                    return false;
                key.SetValue(null, shortcut.Target);
                key.SetValue("Path", Path.GetDirectoryName(shortcut.Target)!);
                key.SetValue(Marker, 1);
            }
            else
            {
                using var key = Registry.CurrentUser.CreateSubKey($@"{Background}\{VerbPrefix}{name}");
                key.SetValue("MUIVerb", name);
                key.SetValue("Icon", shortcut.Target);
                key.SetValue(Marker, 1);
                using var command = key.CreateSubKey("command");
                command.SetValue(null, $"\"{shortcut.Target}\"");
            }
            Log.Info($"Shortcut '{name}' added ({(shortcut.IsRunCommand ? "run" : "desktop menu")}).");
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Warn($"Shortcut '{name}' could not be added: {ex.Message}");
            return false;
        }
    }

    public bool Remove(UserShortcut shortcut)
    {
        var path = shortcut.IsRunCommand ? $@"{AppPaths}\{shortcut.Name}.exe" : $@"{Background}\{VerbPrefix}{shortcut.Name}";
        using (var key = Registry.CurrentUser.OpenSubKey(path))
        {
            if (key?.GetValue(Marker) is null)
                return false; // MOP'un eklemediği kayda dokunulmaz.
        }
        Registry.CurrentUser.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        return true;
    }
}
