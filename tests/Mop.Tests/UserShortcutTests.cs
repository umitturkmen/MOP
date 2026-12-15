using Microsoft.Win32;
using Mop.Core.Startup;
using Mop.Platform.Windows.Startup;

namespace Mop.Tests;

/// <summary>Gerçek HKCU'ya geçici kayıt yazar, test sonunda siler.</summary>
public sealed class UserShortcutTests
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Theory]
    [InlineData("np", true, true)]
    [InlineData("two words", true, false)]
    [InlineData("two words", false, true)]
    [InlineData("bad\\name", false, false)]
    [InlineData("", false, false)]
    public void NamesAreValidated(string name, bool run, bool valid) =>
        Assert.Equal(valid, WindowsUserShortcuts.IsValid(new UserShortcut(name, Notepad, run)));

    [Fact]
    public void AddListAndRemoveBothKinds()
    {
        var shortcuts = new WindowsUserShortcuts();
        var id = $"moptest{Guid.NewGuid():N}"[..20];
        var run = new UserShortcut(id, Notepad, IsRunCommand: true);
        var menu = new UserShortcut(id, Notepad, IsRunCommand: false);
        try
        {
            Assert.True(shortcuts.Add(run));
            Assert.True(shortcuts.Add(menu));
            var listed = shortcuts.List().Where(s => s.Name == id).ToList();
            Assert.Equal(2, listed.Count);
            Assert.All(listed, s => Assert.Equal(Notepad, s.Target));
            Assert.True(shortcuts.Remove(run));
            Assert.True(shortcuts.Remove(menu));
            Assert.DoesNotContain(shortcuts.List(), s => s.Name == id);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Microsoft\Windows\CurrentVersion\App Paths\{id}.exe", false);
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\Directory\Background\shell\MOP.{id}", false);
        }
    }

    [Fact]
    public void ForeignEntriesAreNeverRemoved() =>
        Assert.False(new WindowsUserShortcuts().Remove(new UserShortcut("notepad", Notepad, IsRunCommand: true)));
}
