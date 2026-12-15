using Mop.Core.Programs;
using Xunit;

namespace Mop.Tests.Programs;

public sealed class ProgramFilterEngineTests
{
    private static readonly InstalledApp[] Sample =
    [
        new("1", "Visual Studio", AppSource.Desktop, Publisher: "Microsoft Corporation", SizeBytes: 6L * 1024 * 1024 * 1024, Certificate: CertificateStatus.Verified, RunsAtStartup: true),
        new("2", "Counter-Strike 2", AppSource.Steam, Publisher: "Valve", SizeBytes: 68L * 1024 * 1024 * 1024),
        new("3", "Clipchamp", AppSource.Store, Publisher: "Microsoft", SizeBytes: 200L * 1024 * 1024, Bloat: BloatRating.Safe),
        new("4", "Portable Tool", AppSource.Desktop, Publisher: "Indie", SizeBytes: 500 * 1024, IsUnregistered: true),
        new("5", "Windows Runtime", AppSource.Desktop, Publisher: "Microsoft", IsSystemComponent: true),
    ];

    [Fact]
    public void Filters_microsoft_system_store_and_unregistered()
    {
        var defaultRes = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions());
        Assert.DoesNotContain(defaultRes, a => a.IsSystemComponent);
        Assert.Equal(4, defaultRes.Count);

        var noMs = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { HideMicrosoft = true });
        Assert.DoesNotContain(noMs, a => a.Publisher?.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) == true);
        Assert.Equal(2, noMs.Count);

        var withSys = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { ShowSystemComponents = true });
        Assert.Equal(5, withSys.Count);

        var noStore = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { ShowStoreApps = false });
        Assert.DoesNotContain(noStore, a => a.Source == AppSource.Store);
    }

    [Fact]
    public void Search_modes_and_invert_work()
    {
        var exact = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { Query = "Valve", MatchMode = SearchMatchMode.Exact, TargetProperty = SearchTargetProperty.Publisher });
        Assert.Single(exact);
        Assert.Equal("Counter-Strike 2", exact[0].Name);

        var inverted = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { Query = "Valve", MatchMode = SearchMatchMode.Exact, TargetProperty = SearchTargetProperty.Publisher, InvertResults = true });
        Assert.DoesNotContain(inverted, a => a.Name == "Counter-Strike 2");
        Assert.Equal(3, inverted.Count);

        var regex = ProgramFilterEngine.FilterAndSort(Sample, new ProgramFilterOptions { Query = "^Counter.*2$", MatchMode = SearchMatchMode.Regex, TargetProperty = SearchTargetProperty.Name });
        Assert.Single(regex);
    }

    [Fact]
    public void Size_buckets_classify_gb_mb_kb_and_unknown()
    {
        Assert.Equal(SizeGroupBucket.Gigabytes, ProgramFilterEngine.BucketOf(2L * 1024 * 1024 * 1024));
        Assert.Equal(SizeGroupBucket.Megabytes, ProgramFilterEngine.BucketOf(50L * 1024 * 1024));
        Assert.Equal(SizeGroupBucket.Kilobytes, ProgramFilterEngine.BucketOf(500 * 1024));
        Assert.Equal(SizeGroupBucket.Unknown, ProgramFilterEngine.BucketOf(null));
    }
}
