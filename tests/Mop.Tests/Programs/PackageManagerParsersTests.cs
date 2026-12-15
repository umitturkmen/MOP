using Mop.Core.Programs;
using Xunit;

namespace Mop.Tests.Programs;

public sealed class PackageManagerParsersTests
{
    [Fact]
    public void ParseScoopList_and_Status()
    {
        const string listOut = """
            Installed apps:

            Name    Version Source  Updated             Info
            ----    ------- ------  -------             ----
            git     2.47.0  main    2026-01-01 10:00:00
            ripgrep 14.1.1  main    2026-01-02 12:00:00
            """;
        var apps = PackageManagerParsers.ParseScoopList(listOut);
        Assert.Equal(2, apps.Count);
        Assert.Equal("git", apps[0].Name);
        Assert.Equal(AppSource.Scoop, apps[0].Source);
        Assert.Equal("2.47.0", apps[0].Version);

        const string statusOut = """
            Name    Installed Version Latest Version Missing Dependencies Info
            ----    ----------------- -------------- -------------------- ----
            git     2.47.0            2.48.1
            """;
        var updates = PackageManagerParsers.ParseScoopStatus(statusOut);
        Assert.Single(updates);
        Assert.Equal(new AppUpdate("git", "git", "2.47.0", "2.48.1", "scoop"), updates[0]);
    }

    [Fact]
    public void ParseChocoList_and_Outdated()
    {
        var apps = PackageManagerParsers.ParseChocoList("7zip|24.08\r\nvlc|3.0.21\r\n");
        Assert.Equal(2, apps.Count);
        Assert.Equal(AppSource.Chocolatey, apps[0].Source);
        Assert.Equal("24.08", apps[0].Version);

        var updates = PackageManagerParsers.ParseChocoOutdated("7zip|24.08|24.09|false\r\n");
        Assert.Single(updates);
        Assert.Equal(new AppUpdate("7zip", "7zip", "24.08", "24.09", "choco"), updates[0]);
    }

    [Fact]
    public void ParsePipList_and_Outdated()
    {
        var apps = PackageManagerParsers.ParsePipList("""[{"name":"ruff","version":"0.8.0"},{"name":"pytest","version":"8.3.0"}]""");
        Assert.Equal(2, apps.Count);
        Assert.Equal(AppSource.Pip, apps[0].Source);
        Assert.Equal("ruff", apps[0].Name);

        var updates = PackageManagerParsers.ParsePipOutdated("""[{"name":"ruff","version":"0.8.0","latest_version":"0.9.1"}]""");
        Assert.Single(updates);
        Assert.Equal(new AppUpdate("ruff", "ruff", "0.8.0", "0.9.1", "pip"), updates[0]);
    }

    [Fact]
    public void ParseNpmGlobalList_and_Outdated()
    {
        const string listJson = """
            {
              "dependencies": {
                "typescript": { "version": "5.6.3" },
                "pnpm": { "version": "9.12.0" }
              }
            }
            """;
        var apps = PackageManagerParsers.ParseNpmGlobalList(listJson);
        Assert.Equal(2, apps.Count);
        Assert.Equal(AppSource.Npm, apps[0].Source);

        const string outdatedJson = """
            {
              "typescript": { "current": "5.6.3", "wanted": "5.6.3", "latest": "5.7.2" }
            }
            """;
        var updates = PackageManagerParsers.ParseNpmGlobalOutdated(outdatedJson);
        Assert.Single(updates);
        Assert.Equal(new AppUpdate("typescript", "typescript", "5.6.3", "5.7.2", "npm"), updates[0]);
    }
}
