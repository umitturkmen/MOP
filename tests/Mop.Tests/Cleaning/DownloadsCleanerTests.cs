using Mop.Core.Cleaning;
using Mop.Platform.Windows;
using Xunit;

namespace Mop.Tests.Cleaning;

public sealed class DownloadsCleanerTests
{
    [Fact]
    public void Mop_downloads_cleaner_is_embedded_and_all_options_require_explicit_selection()
    {
        var all = CleanerCatalog.Load(new WindowsCleaningPlatform());
        var downloads = Assert.Single(all, c => c.Id == "mop_downloads");

        Assert.Equal(6, downloads.Options.Count);
        Assert.All(downloads.Options, o => Assert.Equal(CleanerRisk.Caution, o.Risk));
    }
}
