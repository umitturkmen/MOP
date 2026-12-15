using Mop.Core.Cleaning;
using Mop.Core.Profiles;
using Mop.Core.Tweaks;
using Xunit;

namespace Mop.Tests.Profiles;

public sealed class ProfileTests
{
    [Fact]
    public void Serialize_and_Deserialize_roundtrips_profile()
    {
        var original = new MopProfile
        {
            Name = "Workstation",
            Description = "My custom preset",
            CleanupOptions = ["mop_windows.tmp", "mop_dev.npm"],
            PrivacyTweaks = ["disable_telemetry", "disable_copilot"],
            RepairTasks = ["restore_point", "dns_flush"],
        };

        var json = MopProfile.Serialize(original);
        var loaded = MopProfile.Deserialize(json);

        Assert.NotNull(loaded);
        Assert.Equal("Workstation", loaded.Name);
        Assert.Equal(original.CleanupOptions, loaded.CleanupOptions);
        Assert.Equal(original.PrivacyTweaks, loaded.PrivacyTweaks);
        Assert.Equal(original.RepairTasks, loaded.RepairTasks);
    }

    [Fact]
    public void Deserialize_returns_null_on_invalid_json()
    {
        Assert.Null(MopProfile.Deserialize("{ not valid json"));
    }

    [Fact]
    public void BuiltInProfiles_grow_from_Minimal_to_Standard_to_Advanced()
    {
        var cleaners = new[]
        {
            new CleanerDefinition
            {
                Id = "mop_windows",
                Label = "Windows",
                Category = CleanerCategory.System,
                Options =
                [
                    new CleanerOption { Id = "tmp", Label = "Temp", Risk = CleanerRisk.Safe, Actions = [] },
                    new CleanerOption { Id = "updates", Label = "Updates", Risk = CleanerRisk.Caution, Actions = [] },
                    new CleanerOption { Id = "recycle_bin", Label = "Recycle Bin", Risk = CleanerRisk.Caution, Actions = [] },
                ],
            },
            new CleanerDefinition
            {
                Id = "chrome",
                Label = "Chrome",
                Category = CleanerCategory.Browser,
                Options =
                [
                    new CleanerOption { Id = "cache", Label = "Cache", Risk = CleanerRisk.Safe, Actions = [] },
                    new CleanerOption { Id = "cookies", Label = "Cookies", Risk = CleanerRisk.Caution, Actions = [] },
                ],
            },
        };

        var tweaks = new[]
        {
            new TweakDefinition { Id = "t1", Category = "telemetry", Label = "T1", Recommended = true, Apply = [] },
            new TweakDefinition { Id = "t2", Category = "ui", Label = "T2", Recommended = true, Apply = [] },
            new TweakDefinition { Id = "t3", Category = "ai", Label = "T3", Recommended = false, Apply = [] },
        };

        var minimal = BuiltInProfiles.Build(ProfilePreset.Minimal, cleaners, tweaks);
        var standard = BuiltInProfiles.Build(ProfilePreset.Standard, cleaners, tweaks);
        var advanced = BuiltInProfiles.Build(ProfilePreset.Advanced, cleaners, tweaks);

        Assert.Equal(["mop_windows.tmp"], minimal.CleanupOptions);
        Assert.Equal(["t1"], minimal.PrivacyTweaks);

        Assert.Contains("mop_windows.tmp", standard.CleanupOptions);
        Assert.Contains("chrome.cache", standard.CleanupOptions);
        Assert.DoesNotContain("chrome.cookies", standard.CleanupOptions);
        Assert.Equal(["t1", "t2"], standard.PrivacyTweaks);

        Assert.Contains("mop_windows.updates", advanced.CleanupOptions);
        Assert.DoesNotContain("mop_windows.recycle_bin", advanced.CleanupOptions);
        Assert.DoesNotContain("chrome.cookies", advanced.CleanupOptions);
        Assert.Contains("t3", advanced.PrivacyTweaks);
    }
}
