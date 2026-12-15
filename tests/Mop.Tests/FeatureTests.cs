using Mop.Core.Features;
using Mop.Platform.Windows;
using Mop.Platform.Windows.Features;

namespace Mop.Tests;

public sealed class FeatureTests
{
    private static readonly WindowsFeature Wsl = new("wsl", ["A", "B"], ["X"]);

    [Fact]
    public void StateNeedsEveryRequiredName()
    {
        Assert.Equal(FeatureState.Enabled, Wsl.StateIn(new Dictionary<string, int> { ["A"] = 1, ["B"] = 1 }));
        Assert.Equal(FeatureState.Disabled, Wsl.StateIn(new Dictionary<string, int> { ["A"] = 1, ["B"] = 2 }));
        Assert.Equal(FeatureState.Unavailable, Wsl.StateIn(new Dictionary<string, int> { ["A"] = 1 }));
        Assert.Equal(FeatureState.Unavailable, Wsl.StateIn(new Dictionary<string, int> { ["A"] = 3, ["B"] = 1 }));
    }

    [Fact]
    public void EveryFeatureHasHiddenOnAndOffTasks()
    {
        var tasks = new WindowsRepairPlatform().Tasks;
        foreach (var feature in WindowsFeatures.All)
        {
            var on = tasks.Single(t => t.Id == WindowsFeature.TaskId(feature.Id, enable: true));
            var off = tasks.Single(t => t.Id == WindowsFeature.TaskId(feature.Id, enable: false));
            Assert.True(on.Hidden && off.Hidden && on.RequiresAdmin && off.RequiresAdmin);
            Assert.All(on.Steps, s => Assert.Contains("/Enable-Feature", s.Arguments));
            Assert.All(off.Steps, s => Assert.Contains("/Disable-Feature", s.Arguments));
            // Ek bileşenler yoksa hata görevi durdurmaz; ana bileşenler durdurur.
            Assert.Equal(feature.Extras.Count, on.Steps.Count(s => s.ContinueOnError));
        }
        Assert.True(File.Exists(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\Dism.exe")));
    }

    [Fact]
    public async Task StatesAreReadWithoutAdmin()
    {
        var states = await new WindowsFeatures().ReadStatesAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(states);
        // Her Windows 10/11'de bulunan bileşenler.
        Assert.Contains("NetFx3", states.Keys);
        Assert.Contains("Microsoft-Windows-Subsystem-Linux", states.Keys);
    }

    [Fact]
    public void EveryFeatureIsLabelledInBothLanguages()
    {
        foreach (var language in Mop.Core.Localization.Loc.Supported)
        {
            var keys = Mop.Core.Localization.Loc.Keys(language);
            foreach (var feature in WindowsFeatures.All)
            {
                Assert.Contains($"features.{feature.Id}", keys);
                Assert.Contains($"features.{feature.Id}.desc", keys);
            }
        }
    }
}
