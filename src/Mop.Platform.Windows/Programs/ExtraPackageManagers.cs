using System.Diagnostics;
using System.Text;
using Mop.Core.Logging;
using Mop.Core.Programs;

namespace Mop.Platform.Windows.Programs;

/// <summary>Scoop, Chocolatey, pip ve npm global paketlerini (yalnızca kurulu olanlardan) listeler ve günceller.</summary>
internal static class ExtraPackageManagers
{
    public static async Task<IReadOnlyList<InstalledApp>> ListInstalledAsync(CancellationToken cancellationToken)
    {
        var tasks = new List<Task<IReadOnlyList<InstalledApp>>>
        {
            ListScoopAsync(cancellationToken),
            ListChocoAsync(cancellationToken),
            ListPipAsync(cancellationToken),
            ListNpmAsync(cancellationToken),
        };
        var results = await Task.WhenAll(tasks);
        return results.SelectMany(r => r).ToList();
    }

    public static async Task<IReadOnlyList<AppUpdate>> ListUpdatesAsync(CancellationToken cancellationToken)
    {
        var tasks = new List<Task<IReadOnlyList<AppUpdate>>>
        {
            ListScoopUpdatesAsync(cancellationToken),
            ListChocoUpdatesAsync(cancellationToken),
            ListPipUpdatesAsync(cancellationToken),
            ListNpmUpdatesAsync(cancellationToken),
        };
        var results = await Task.WhenAll(tasks);
        return results.SelectMany(r => r).ToList();
    }

    public static async Task<bool> UninstallAsync(InstalledApp app, CancellationToken cancellationToken)
    {
        var (exe, args) = app.Source switch
        {
            AppSource.Scoop => (FindCommand("scoop.cmd", "scoop.ps1"), new[] { "uninstall", app.Name }),
            AppSource.Chocolatey => (FindCommand("choco.exe"), new[] { "uninstall", app.Name, "-y" }),
            AppSource.Pip => (FindCommand("pip.exe", "pip3.exe"), new[] { "uninstall", "-y", app.Name }),
            AppSource.Npm => (FindCommand("npm.cmd"), new[] { "uninstall", "-g", app.Name }),
            _ => (null, Array.Empty<string>()),
        };
        if (exe is null)
            return false;
        var (code, _) = await RunAsync(exe, args, null, TimeSpan.FromMinutes(3), cancellationToken);
        return code == 0;
    }

    public static async Task<bool> UpgradeAsync(AppUpdate update, Action<string> output, CancellationToken cancellationToken)
    {
        var (exe, args) = update.Source switch
        {
            "scoop" => (FindCommand("scoop.cmd"), new[] { "update", update.Id }),
            "choco" => (FindCommand("choco.exe"), new[] { "upgrade", update.Id, "-y" }),
            "pip" => (FindCommand("pip.exe", "pip3.exe"), new[] { "install", "--upgrade", update.Id }),
            "npm" => (FindCommand("npm.cmd"), new[] { "install", "-g", $"{update.Id}@latest" }),
            _ => (null, Array.Empty<string>()),
        };
        if (exe is null)
            return false;
        var (code, _) = await RunAsync(exe, args, output, TimeSpan.FromMinutes(5), cancellationToken);
        return code == 0;
    }

    private static async Task<IReadOnlyList<InstalledApp>> ListScoopAsync(CancellationToken ct)
    {
        var exe = FindCommand("scoop.cmd");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["list"], null, TimeSpan.FromSeconds(15), ct);
        return code == 0 ? PackageManagerParsers.ParseScoopList(text) : [];
    }

    private static async Task<IReadOnlyList<AppUpdate>> ListScoopUpdatesAsync(CancellationToken ct)
    {
        var exe = FindCommand("scoop.cmd");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["status"], null, TimeSpan.FromSeconds(20), ct);
        return code == 0 ? PackageManagerParsers.ParseScoopStatus(text) : [];
    }

    private static async Task<IReadOnlyList<InstalledApp>> ListChocoAsync(CancellationToken ct)
    {
        var exe = FindCommand("choco.exe");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["list", "--limit-output"], null, TimeSpan.FromSeconds(15), ct);
        return code == 0 ? PackageManagerParsers.ParseChocoList(text) : [];
    }

    private static async Task<IReadOnlyList<AppUpdate>> ListChocoUpdatesAsync(CancellationToken ct)
    {
        var exe = FindCommand("choco.exe");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["outdated", "--limit-output"], null, TimeSpan.FromSeconds(25), ct);
        return code == 0 ? PackageManagerParsers.ParseChocoOutdated(text) : [];
    }

    private static async Task<IReadOnlyList<InstalledApp>> ListPipAsync(CancellationToken ct)
    {
        var exe = FindCommand("pip.exe", "pip3.exe");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["list", "--format=json", "--disable-pip-version-check"], null, TimeSpan.FromSeconds(15), ct);
        return code == 0 ? PackageManagerParsers.ParsePipList(text) : [];
    }

    private static async Task<IReadOnlyList<AppUpdate>> ListPipUpdatesAsync(CancellationToken ct)
    {
        var exe = FindCommand("pip.exe", "pip3.exe");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["list", "--outdated", "--format=json", "--disable-pip-version-check"], null, TimeSpan.FromSeconds(30), ct);
        return code == 0 ? PackageManagerParsers.ParsePipOutdated(text) : [];
    }

    private static async Task<IReadOnlyList<InstalledApp>> ListNpmAsync(CancellationToken ct)
    {
        var exe = FindCommand("npm.cmd");
        if (exe is null)
            return [];
        var (code, text) = await RunAsync(exe, ["list", "-g", "--depth=0", "--json"], null, TimeSpan.FromSeconds(15), ct);
        return string.IsNullOrWhiteSpace(text) ? [] : PackageManagerParsers.ParseNpmGlobalList(text);
    }

    private static async Task<IReadOnlyList<AppUpdate>> ListNpmUpdatesAsync(CancellationToken ct)
    {
        var exe = FindCommand("npm.cmd");
        if (exe is null)
            return [];
        // npm outdated güncelleme bulunca exit code 1 döner; çıktıyı yine de ayrıştırırız.
        var (_, text) = await RunAsync(exe, ["outdated", "-g", "--json"], null, TimeSpan.FromSeconds(25), ct);
        return string.IsNullOrWhiteSpace(text) ? [] : PackageManagerParsers.ParseNpmGlobalOutdated(text);
    }

    private static string? FindCommand(params string[] names)
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathVar.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var name in names)
            {
                try
                {
                    var full = Path.Combine(dir, name);
                    if (File.Exists(full))
                        return full;
                }
                catch (ArgumentException)
                {
                }
            }
        }
        return null;
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(
        string fileName,
        string[] arguments,
        Action<string>? output,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(timeout);

        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var arg in arguments)
            startInfo.ArgumentList.Add(arg);

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
                return (-1, "");
            var sb = new StringBuilder();
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(linked.Token)) is not null)
            {
                sb.AppendLine(line);
                if (output is not null && line.Trim().Length > 0)
                    output(line.Trim());
            }
            await process.WaitForExitAsync(linked.Token);
            return (process.ExitCode, sb.ToString());
        }
        catch (Exception ex) when (ex is OperationCanceledException or System.ComponentModel.Win32Exception or IOException)
        {
            Log.Warn($"Package manager command failed ({Path.GetFileName(fileName)}): {ex.Message}");
            return (-1, "");
        }
    }
}
