using Mop.Core.Cleaning;
using Mop.Core.Features;
using Mop.Core.Programs;
using Mop.Core.Repair;
using Mop.Core.Safety;
using Mop.Core.Startup;
using Mop.Core.Tweaks;
using Xunit;

namespace Mop.Tests.Safety;

public sealed class SafetyClassifierTests
{
    [Fact]
    public void Cleaner_options_get_distinct_levels_and_specific_reasons()
    {
        var browser = new CleanerDefinition
        {
            Id = "chrome",
            Label = "Google Chrome",
            Category = CleanerCategory.Browser,
            Options = [],
        };

        var cache = SafetyClassifier.ForCleaner(browser, new CleanerOption { Id = "cache", Label = "Cache", Actions = [], Risk = CleanerRisk.Safe });
        var cookies = SafetyClassifier.ForCleaner(browser, new CleanerOption { Id = "cookies", Label = "Cookies", Actions = [], Risk = CleanerRisk.Caution });
        var passwords = SafetyClassifier.ForCleaner(browser, new CleanerOption { Id = "passwords", Label = "Passwords", Actions = [], Risk = CleanerRisk.Caution });

        Assert.Equal(SafetyLevel.Safe, cache.Level);
        Assert.Equal(SafetyLevel.Preference, cookies.Level);
        Assert.Equal(SafetyLevel.Risky, passwords.Level);
        Assert.NotEqual(cache.Reason, cookies.Reason);
        Assert.NotEqual(cookies.Reason, passwords.Reason);
        Assert.Contains("Chrome", cache.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Chrome", cookies.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Windows_features_classify_smb1_as_risky_and_wsl_as_safe()
    {
        var smb1 = SafetyClassifier.ForFeature(new WindowsFeature("smb1", ["SMB1Protocol"], [], RecommendOff: true));
        var wsl = SafetyClassifier.ForFeature(new WindowsFeature("wsl", ["Microsoft-Windows-Subsystem-Linux"], []));
        var hyperv = SafetyClassifier.ForFeature(new WindowsFeature("hyperv", ["Microsoft-Hyper-V-All"], []));

        Assert.Equal(SafetyLevel.Risky, smb1.Level);
        Assert.Equal(SafetyLevel.Safe, wsl.Level);
        Assert.Equal(SafetyLevel.Preference, hyperv.Level);
        Assert.NotEqual(smb1.Reason, wsl.Reason);
        Assert.NotEqual(wsl.Reason, hyperv.Reason);
    }

    [Fact]
    public void Startup_items_distinguish_drivers_sync_and_apps()
    {
        var audio = SafetyClassifier.ForStartup(new StartupItem("Realtek HD Audio", StartupSource.RunMachine, "RtkAudUService64.exe", true, true, Publisher: "Realtek"));
        var onedrive = SafetyClassifier.ForStartup(new StartupItem("OneDrive", StartupSource.RunUser, "OneDrive.exe", true, false, Publisher: "Microsoft"));
        var discord = SafetyClassifier.ForStartup(new StartupItem("Discord", StartupSource.RunUser, "Discord.exe", true, false, Publisher: "Discord Inc."));

        Assert.Equal(SafetyLevel.Risky, audio.Level);
        Assert.Equal(SafetyLevel.Preference, onedrive.Level);
        Assert.Equal(SafetyLevel.Safe, discord.Level);
        Assert.Contains("Realtek", audio.Reason);
        Assert.Contains("OneDrive", onedrive.Reason);
        Assert.Contains("Discord", discord.Reason);
    }

    [Fact]
    public void Apps_and_leftovers_classify_by_risk()
    {
        var runtime = new InstalledApp("1", "Microsoft Visual C++ 2022 Redistributable", AppSource.Desktop, Publisher: "Microsoft");
        var bloat = new InstalledApp("2", "Clipchamp", AppSource.Store, Bloat: BloatRating.Safe);
        var userApp = new InstalledApp("3", "7-Zip", AppSource.Desktop, InstallLocation: @"C:\Program Files\7-Zip");

        Assert.Equal(SafetyLevel.Risky, SafetyClassifier.ForApp(runtime).Level);
        Assert.Equal(SafetyLevel.Safe, SafetyClassifier.ForApp(bloat).Level);
        Assert.Equal(SafetyLevel.Preference, SafetyClassifier.ForApp(userApp).Level);

        var orphanStart = SafetyClassifier.ForLeftover(new Leftover(@"HKCU\Run", true, false, LeftoverKind.Startup, "7-Zip"), userApp);
        var hklmKey = SafetyClassifier.ForLeftover(new Leftover(@"HKLM\SOFTWARE\7-Zip", true, true, LeftoverKind.Folder), userApp);
        Assert.Equal(SafetyLevel.Safe, orphanStart.Level);
        Assert.Equal(SafetyLevel.Risky, hklmKey.Level);
    }

    [Fact]
    public void Tweaks_and_repairs_classify_properly()
    {
        var safeTweak = new TweakDefinition { Id = "t1", Category = "privacy", Label = "Disable Ads", Apply = [], Recommended = true };
        var riskyTweak = new TweakDefinition { Id = "t2", Category = "services", Label = "Disable Telemetry Service", Apply = [], RequiresReboot = true };

        Assert.Equal(SafetyLevel.Safe, SafetyClassifier.ForTweak(safeTweak).Level);
        Assert.Equal(SafetyLevel.Risky, SafetyClassifier.ForTweak(riskyTweak).Level);

        var safeRepair = new RepairTask("sfc", RepairCategory.System, []);
        var riskyRepair = new RepairTask("wipe_free_space", RepairCategory.Security, [], Disruptive: true);

        Assert.Equal(SafetyLevel.Safe, SafetyClassifier.ForRepair(safeRepair).Level);
        Assert.Equal(SafetyLevel.Risky, SafetyClassifier.ForRepair(riskyRepair).Level);
    }
}
