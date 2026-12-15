using System.Diagnostics;
using Microsoft.Win32;
using Mop.Core.Abstractions;
using Mop.Core.Logging;

namespace Mop.Platform.Windows.Programs;

public enum EdgeRemovalResult
{
    Removed,
    NotInstalled,
    Declined,
    Failed,
}

/// <summary>
/// Microsoft Edge'i zorla kaldırır (Win11Debloat'ın Invoke-ForceRemoveEdge yöntemi, MIT).
/// Microsoft AB dışında kaldırmayı kilitler; kilit sahte bir eski Edge dosyası ve EdgeUpdateDev\AllowUninstall
/// ile açılır. WebView2 ve kullanıcı profili (yer imleri, şifreler) silinmez.
/// </summary>
public static class EdgeRemover
{
    public const string ElevatedCommandName = "edge-remove";

    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge";

    public static bool IsInstalled() => FindSetup() is not null;

    public static async Task<EdgeRemovalResult> RemoveAsync(IElevation elevation, CancellationToken cancellationToken = default)
    {
        if (!IsInstalled())
            return EdgeRemovalResult.NotInstalled;
        try
        {
            var code = await elevation.RunElevatedAsync(ElevatedCommandName, [], cancellationToken);
            return code == ElevatedCommand.Ok && !IsInstalled() ? EdgeRemovalResult.Removed : EdgeRemovalResult.Failed;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return EdgeRemovalResult.Declined;
        }
    }

    /// <summary>Kaldırıcının yolu; kayıt defterindeki komut değil, sadece doğrulanmış setup.exe kullanılır.</summary>
    internal static string? FindSetup()
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var key = hklm.OpenSubKey(UninstallKey);
        return key?.GetValue("UninstallString") is string command
            ? ParseSetupPath(command, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86))
            : null;
    }

    internal static string? ParseSetupPath(string uninstallString, string programFilesX86)
    {
        var text = uninstallString.Trim();
        string path;
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
                return null;
            path = text[1..end];
        }
        else
        {
            var space = text.IndexOf(" --", StringComparison.Ordinal);
            path = space < 0 ? text : text[..space];
        }
        var root = Path.Combine(programFilesX86, "Microsoft", "Edge", "Application") + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(path);
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && full.EndsWith(@"\Installer\setup.exe", StringComparison.OrdinalIgnoreCase)
            ? full
            : null;
    }

    /// <summary>Yetkili süreçte çalışır.</summary>
    public static int RemoveElevated()
    {
        var setup = FindSetup();
        if (setup is null || !File.Exists(setup))
            return ElevatedCommand.Failed;

        using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
        using (var dev = hklm.CreateSubKey(@"SOFTWARE\Microsoft\EdgeUpdateDev"))
            dev.SetValue("AllowUninstall", "");

        // Sahte eski Edge: sadece biz oluşturduysak sonunda silinir.
        var stubDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemApps", "Microsoft.MicrosoftEdge_8wekyb3d8bbwe");
        var stub = Path.Combine(stubDir, "MicrosoftEdge.exe");
        var createdDir = !Directory.Exists(stubDir);
        var createdStub = !File.Exists(stub);
        Directory.CreateDirectory(stubDir);
        if (createdStub)
            File.WriteAllBytes(stub, []);

        int exitCode;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(setup)
            {
                ArgumentList = { "--uninstall", "--msedge", "--channel=stable", "--system-level", "--force-uninstall" },
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            process.WaitForExit();
            exitCode = process.ExitCode;
        }
        finally
        {
            if (createdStub)
                File.Delete(stub);
            if (createdDir && !Directory.EnumerateFileSystemEntries(stubDir).Any())
                Directory.Delete(stubDir);
        }
        Log.Info($"Edge uninstaller exited with {exitCode}.");
        RemoveShortcutsAndAutostart();
        return FindSetup() is null ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private static void RemoveShortcutsAndAutostart()
    {
        string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";
        string[] shortcuts =
        [
            Path.Combine(Env("ProgramData"), @"Microsoft\Windows\Start Menu\Programs\Microsoft Edge.lnk"),
            Path.Combine(Env("APPDATA"), @"Microsoft\Internet Explorer\Quick Launch\Microsoft Edge.lnk"),
            Path.Combine(Env("APPDATA"), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Microsoft Edge.lnk"),
            Path.Combine(Env("PUBLIC"), @"Desktop\Microsoft Edge.lnk"),
            Path.Combine(Env("USERPROFILE"), @"Desktop\Microsoft Edge.lnk"),
        ];
        foreach (var shortcut in shortcuts.Where(File.Exists))
        {
            try
            {
                File.Delete(shortcut);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"Edge shortcut could not be removed: {ex.Message}");
            }
        }
        foreach (var keyPath in new[] { @"Software\Microsoft\Windows\CurrentVersion\Run", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run" })
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key is null)
                continue;
            foreach (var name in key.GetValueNames().Where(n => n.StartsWith("MicrosoftEdgeAutoLaunch_", StringComparison.Ordinal) || n == "Microsoft Edge Update"))
                key.DeleteValue(name, throwOnMissingValue: false);
        }
    }
}
