using Microsoft.Win32;
using Mop.Core.Programs;
using Mop.Platform.Windows.Programs;
using Mop.Tests.Cleaning;

namespace Mop.Tests;

public sealed class OrphanEntryTests
{
    [Fact]
    public void OnlyMissingProgramsInsideTheAppFolderAreOrphans()
    {
        using var box = new Sandbox();
        var folder = Path.Combine(box.Root, "App");
        var existing = box.File(@"App\still.exe");
        string[] folders = [folder];

        Assert.True(OrphanEntries.IsOrphan($"\"{folder}\\gone.exe\" --tray", folders));
        Assert.False(OrphanEntries.IsOrphan($"\"{existing}\" --tray", folders));
        Assert.False(OrphanEntries.IsOrphan($"\"{box.Root}\\Other\\gone.exe\"", folders));
        Assert.False(OrphanEntries.IsOrphan(@"C:\Windows\System32\gone.exe", [@"C:\Windows"]));
        Assert.False(OrphanEntries.IsOrphan("gone.exe", folders));
    }

    /// <summary>HKCU\...\Run altına geçici bir değer yazar ve test sonunda kaldırır.</summary>
    [Fact]
    public void OrphanStartupEntryIsFoundAndRemoved()
    {
        using var box = new Sandbox();
        var folder = Path.Combine(box.Root, "App");
        var name = $"MOP-Test-{Guid.NewGuid():N}";
        using var run = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run");
        run.SetValue(name, $"\"{folder}\\gone.exe\" /background");
        try
        {
            var leftover = Assert.Single(OrphanEntries.Find([folder]), l => l.Name == name);
            Assert.Equal(LeftoverKind.Startup, leftover.Kind);
            Assert.False(leftover.RequiresAdmin);
            Assert.True(OrphanEntries.Remove(leftover, [folder]));
            Assert.Null(run.GetValue(name));
        }
        finally
        {
            run.DeleteValue(name, throwOnMissingValue: false);
        }
    }
}
