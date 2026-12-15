using System.Diagnostics;
using Mop.Core.Startup;
using Mop.Platform.Windows.Startup;

namespace Mop.Tests;

/// <summary>Kendi klasöründe (\MOP-Tests\) geçici bir kullanıcı görevi oluşturur; test sonunda kalmaz.</summary>
public sealed class ScheduledTaskTests
{
    private static void PowerShell(string script)
    {
        using var p = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", script]) { CreateNoWindow = true })!;
        p.WaitForExit();
    }

    [Fact]
    public async Task TaskCanBeRunAndDeletedWithBackup()
    {
        var name = $"mop-test-{Guid.NewGuid():N}";
        PowerShell($"Register-ScheduledTask -TaskPath '\\MOP-Tests\\' -TaskName '{name}' -Action (New-ScheduledTaskAction -Execute 'cmd.exe' -Argument '/c exit') | Out-Null");
        var manager = new WindowsStartupManager(elevation: null);
        try
        {
            var item = manager.List().Single(i => i.Source == StartupSource.ScheduledTask && i.Name == name);
            Assert.True(await manager.RunTaskAsync(item, start: true, TestContext.Current.CancellationToken));
            Assert.True(await manager.DeleteTaskAsync(item, TestContext.Current.CancellationToken));
            Assert.DoesNotContain(manager.List(), i => i.Name == name);

            var backups = Directory.GetFiles(Path.Combine(Mop.Core.AppPaths.DataDir, "task-backups"), $"{name}-*.xml");
            var backup = Assert.Single(backups);
            Assert.Contains("cmd.exe", File.ReadAllText(backup));
            File.Delete(backup);
        }
        finally
        {
            PowerShell($"Unregister-ScheduledTask -TaskPath '\\MOP-Tests\\' -TaskName '{name}' -Confirm:$false -ErrorAction SilentlyContinue");
        }
    }
}
