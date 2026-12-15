using Mop.Platform.Windows.Startup;

namespace Mop.Tests;

public sealed class ContextMenuTests
{
    [Theory]
    [InlineData(@"""C:\Program Files\Notepad++\notepad++.exe"" ""%1""", false)]
    [InlineData(@"C:\Windows\System32\cmd.exe /s /k pushd ""%V""", true)]
    [InlineData(@"%SystemRoot%\system32\shell32.dll", true)]
    [InlineData(@"cmd.exe /c echo", true)]
    public void WindowsOwnItemsAreRecognised(string command, bool isWindows) =>
        Assert.Equal(isWindows, WindowsContextMenu.IsWindowsFile(command));

    [Fact]
    public void ListingOnlyReadsAndShowsThirdPartyItems()
    {
        var items = new WindowsContextMenu(elevation: null).List();
        Assert.Equal(items.Count, items.DistinctBy(i => i.Id).Count());
        Assert.All(items, i =>
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Name));
            Assert.False(WindowsContextMenu.IsWindowsFile(i.Target!));
        });
    }
}
