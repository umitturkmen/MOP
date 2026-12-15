using System.Diagnostics;
using Mop.Core.Logging;

namespace Mop.Platform.Windows;

public enum AutoCleanFrequency
{
    Off,
    Weekly,
    Monthly,
}

/// <summary>
/// Görev Zamanlayıcı'da kullanıcı yetkisiyle çalışan MOP temizlik görevi (Sophia/WindowsCleaner fikri).
/// Sadece güvenli öğeleri temizler, Windows onayı istemez.
/// </summary>
public static class AutoCleanSchedule
{
    public const string TaskName = @"MOP\Otomatik temizlik";

    public static AutoCleanFrequency Current()
    {
        var (code, output) = SchTasks("/Query", "/TN", TaskName, "/XML");
        if (code != 0)
            return AutoCleanFrequency.Off;
        return output.Contains("<ScheduleByMonth>", StringComparison.Ordinal) ? AutoCleanFrequency.Monthly : AutoCleanFrequency.Weekly;
    }

    public static bool Set(AutoCleanFrequency frequency, string exePath)
    {
        if (frequency == AutoCleanFrequency.Off)
            return SchTasks("/Delete", "/TN", TaskName, "/F").ExitCode is 0 or 1;

        var command = $"\"{exePath}\" clean --scheduled";
        var (code, _) = frequency == AutoCleanFrequency.Weekly
            ? SchTasks("/Create", "/TN", TaskName, "/TR", command, "/SC", "WEEKLY", "/D", "SUN", "/ST", "12:00", "/F")
            : SchTasks("/Create", "/TN", TaskName, "/TR", command, "/SC", "MONTHLY", "/D", "1", "/ST", "12:00", "/F");
        Log.Info($"Auto clean schedule set to {frequency}: exit {code}.");
        return code == 0;
    }

    private static (int ExitCode, string Output) SchTasks(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("schtasks.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }
}
