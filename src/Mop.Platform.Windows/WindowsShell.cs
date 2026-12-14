using System.Diagnostics;

namespace Mop.Platform.Windows;

public static class WindowsShell
{
    /// <summary>Görev çubuğu ve Gezgin ayarlarının hemen görünmesi için Explorer'ı yeniden başlatır.</summary>
    public static void RestartExplorer()
    {
        foreach (var process in Process.GetProcessesByName("explorer"))
        {
            using (process)
                process.Kill();
        }
        // Windows çoğu zaman kendisi yeniden açar; açmazsa biz açarız.
        Thread.Sleep(1500);
        if (Process.GetProcessesByName("explorer").Length == 0)
            Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
    }

    public static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = true });
    }
}
