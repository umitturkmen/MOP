using Mop.Core.Updates;
using Xunit;

namespace Mop.Tests.Updates;

public sealed class UpdateCheckerTests
{
    [Fact]
    public void ParseGitHubRelease_parses_valid_release_and_ignores_drafts()
    {
        const string json = """
            {
              "tag_name": "v0.7.0",
              "html_url": "https://github.com/umitturkmen/MOP/releases/tag/v0.7.0",
              "body": "Bug fixes and improvements",
              "draft": false,
              "prerelease": false
            }
            """;

        var rel = UpdateChecker.ParseGitHubRelease(json);
        Assert.NotNull(rel);
        Assert.Equal("v0.7.0", rel.TagName);
        Assert.Equal(new Version(0, 7, 0), rel.Version);
        Assert.StartsWith("https://github.com/", rel.Url);

        Assert.True(UpdateChecker.IsNewer(new Version(0, 6, 0), rel.Version));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 7, 0), rel.Version));
        Assert.False(UpdateChecker.IsNewer(new Version(0, 8, 0), rel.Version));

        const string draftJson = """{"tag_name":"v0.8.0","html_url":"https://github.com/a/b","draft":true}""";
        Assert.Null(UpdateChecker.ParseGitHubRelease(draftJson));
    }
}
