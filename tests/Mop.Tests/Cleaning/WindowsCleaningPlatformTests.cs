using Mop.Platform.Windows;

namespace Mop.Tests.Cleaning;

public class WindowsCleaningPlatformTests
{
    private readonly WindowsCleaningPlatform _platform = new();
    private static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    [Fact]
    public void BleachBit_variables_are_defined()
    {
        Assert.Equal([Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\x"],
            _platform.Expander.Expand(@"%CommonAppData%\x"));
        Assert.Equal([Path.Combine(Profile, "AppData", "LocalLow", "x")], _platform.Expander.Expand(@"%LocalAppDataLow%\x"));
        Assert.Equal(2, _platform.Expander.Expand(@"%WindowsSystem%\x").Count);
    }

    [Fact]
    public void Personal_and_system_folders_are_protected()
    {
        Assert.False(_platform.Guard.CanDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "a.txt")));
        Assert.False(_platform.Guard.CanDelete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "a.txt")));
        Assert.False(_platform.Guard.CanDelete(Path.Combine(Profile, "Downloads", "setup.exe")));
        Assert.False(_platform.Guard.CanDelete(Path.Combine(Windows, "WinSxS", "x.dll")));
        Assert.False(_platform.Guard.CanDelete(Path.Combine(Windows, "System32", "config", "SAM")));
        Assert.False(_platform.Guard.CanDelete(Path.GetTempPath()));
        Assert.True(_platform.Guard.CanDelete(Path.Combine(Path.GetTempPath(), "setup123.tmp")));
    }

    [Fact]
    public void Only_paths_outside_the_profile_require_admin()
    {
        Assert.True(_platform.RequiresAdmin(Path.Combine(Windows, "Temp", "x")));
        Assert.False(_platform.RequiresAdmin(Path.Combine(Profile, "AppData", "Local", "Temp", "x")));
        Assert.True(_platform.RegistryRequiresAdmin(@"HKLM\Software\X"));
        Assert.False(_platform.RegistryRequiresAdmin(@"HKCU\Software\X"));
    }

    [Fact]
    public void Recycle_bin_can_be_measured() => Assert.NotNull(_platform.ScanSpecial("mop.recyclebin"));

    [Fact]
    public void Registry_lookup_finds_existing_keys_only()
    {
        Assert.True(_platform.RegistryExists(@"HKCU\Software\Microsoft", null));
        Assert.False(_platform.RegistryExists(@"HKCU\Software\NoSuchVendor\NoSuchKey", null));
    }

    [Fact]
    public void Shallow_registry_keys_are_never_deleted() =>
        Assert.False(_platform.DeleteRegistry(@"HKCU\Software", null));
}
