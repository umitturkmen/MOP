using Mop.Core.Programs;
using Mop.Platform.Windows.Programs;

namespace Mop.Tests;

public sealed class SteamTests
{
    private const string Manifest = """
        "AppState"
        {
        	"appid"		"730"
        	"Universe"		"1"
        	"name"		"Counter-Strike 2"
        	"installdir"		"Counter-Strike Global Offensive"
        	"SizeOnDisk"		"61234567890"
        	"InstalledDepots"
        	{
        		"2347771"
        		{
        			"manifest"		"123"
        			"size"		"5"
        		}
        	}
        }
        """;

    [Fact]
    public void ManifestIsParsed()
    {
        var app = SteamLibrary.ParseManifest(Manifest, @"D:\SteamLibrary\steamapps")!;
        Assert.Equal("steam|730", app.Id);
        Assert.Equal("Counter-Strike 2", app.Name);
        Assert.Equal(AppSource.Steam, app.Source);
        Assert.Equal(61234567890, app.SizeBytes);
        Assert.Equal(@"D:\SteamLibrary\steamapps\common\Counter-Strike Global Offensive", app.InstallLocation);
        Assert.Equal("steam://uninstall/730", app.UninstallCommand);
    }

    [Theory]
    [InlineData("steam://uninstall/730", true)]
    [InlineData("steam://uninstall/730 & calc", false)]
    [InlineData("steam://run/730", false)]
    public void OnlyUninstallUrlsAreOpened(string url, bool expected) => Assert.Equal(expected, SteamLibrary.UninstallUrl().IsMatch(url));

    [Fact]
    public void InstalledGamesAreListedOnce()
    {
        var games = SteamLibrary.List();
        Assert.Equal(games.Count, games.DistinctBy(g => g.Id).Count());
        Assert.All(games, g => Assert.Matches(@"^steam://uninstall/\d+$", g.UninstallCommand!));
    }
}
