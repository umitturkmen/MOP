using System.Diagnostics;
using Mop.Platform.Windows;
using Mop.Tests.Cleaning;

namespace Mop.Tests;

public sealed class FileLockTests
{
    [Fact]
    public void FindsThisProcessButNeverOffersToEndIt()
    {
        using var box = new Sandbox();
        var path = box.File("locked.bin");
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var holder = Assert.Single(new WindowsFileActions().WhoIsUsing(path)!);
            Assert.Equal(Environment.ProcessId, holder.Id);
            Assert.False(holder.CanEnd);
        }
        Assert.Empty(new WindowsFileActions().WhoIsUsing(path)!);
    }

    [Fact]
    public async Task EndsAnotherProcessThatHoldsTheFile()
    {
        using var box = new Sandbox();
        var path = box.File("held.bin");
        var script = $"$f=[IO.File]::Open('{path}','Open','ReadWrite','None'); Write-Output ready; Start-Sleep 60";
        using var holder = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", script])
        {
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        })!;
        try
        {
            Assert.Equal("ready", await holder.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken));
            var actions = new WindowsFileActions();
            var found = Assert.Single(actions.WhoIsUsing(path)!);
            Assert.Equal(holder.Id, found.Id);
            Assert.True(found.CanEnd);

            Assert.False(actions.EndProcess(found with { StartTime = found.StartTime + 1 })); // Başka bir süreç sayılır.
            Assert.False(holder.HasExited);
            Assert.True(actions.EndProcess(found));
            Assert.True(holder.HasExited);
        }
        finally
        {
            if (!holder.HasExited)
                holder.Kill();
        }
    }
}
