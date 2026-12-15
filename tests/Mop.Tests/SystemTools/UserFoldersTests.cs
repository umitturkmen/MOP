using Mop.Core.SystemTools;
using Mop.Platform.Windows.SystemTools;
using Xunit;

namespace Mop.Tests.SystemTools;

public sealed class UserFoldersTests
{
    [Theory]
    [InlineData(@"C:\Users\Alice\Documents", @"D:\Documents", null)]
    [InlineData(@"C:\Users\Alice\Documents", @"C:\Users\Alice\Documents", "folders.err.same")]
    [InlineData(@"C:\Users\Alice\Documents", @"D:\", "folders.err.root")]
    [InlineData(@"C:\Users\Alice\Documents", @"C:\Users\Alice\Documents\Sub", "folders.err.nested")]
    [InlineData(@"C:\Users\Alice\Documents", @"C:\Windows\Docs", "folders.err.system")]
    [InlineData(@"C:\Users\Alice\Documents", "relative/path", "folders.err.invalid")]
    public void ValidateTarget_enforces_safety_rules(string current, string target, string? expectedError)
    {
        var err = UserFolderPolicy.ValidateTarget(current, target, windowsDir: @"C:\Windows");
        Assert.Equal(expectedError, err);
    }

    [Fact]
    public void WindowsUserFolders_lists_six_known_folders_and_default_apps()
    {
        var mgr = new WindowsUserFolders();
        var folders = mgr.ListFolders();
        Assert.Equal(6, folders.Count);
        Assert.All(folders, f => Assert.False(string.IsNullOrWhiteSpace(f.CurrentPath)));

        var defaults = mgr.ListDefaultApps();
        Assert.NotEmpty(defaults);
    }
}
