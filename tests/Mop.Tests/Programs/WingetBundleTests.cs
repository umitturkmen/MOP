using Mop.Core.Programs;
using Mop.Platform.Windows.Programs;
using Xunit;

namespace Mop.Tests.Programs;

public sealed class WingetBundleTests
{
    [Fact]
    public void ParseSearch_extracts_name_id_and_version()
    {
        const string output = """
            Name                 Id                         Version  Source
            -----------------------------------------------------------------
            Obsidian             Obsidian.Obsidian          1.7.7    winget
            Blender              BlenderFoundation.Blender  4.3.0    winget
            """;

        var results = WingetParser.ParseSearch(output);
        Assert.Equal(2, results.Count);
        Assert.Equal(new WingetSearchResult("Obsidian", "Obsidian.Obsidian", "1.7.7"), results[0]);
        Assert.Equal(new WingetSearchResult("Blender", "BlenderFoundation.Blender", "4.3.0"), results[1]);
    }

    [Fact]
    public void AppBundle_serializes_and_deserializes_clean_unique_ids()
    {
        var json = AppBundle.Serialize(["Git.Git", "VideoLAN.VLC", "git.git", "invalid id"]);
        var loaded = AppBundle.Deserialize(json);

        Assert.NotNull(loaded);
        Assert.Equal(["Git.Git", "VideoLAN.VLC"], loaded);
        Assert.Null(AppBundle.Deserialize("not json"));
    }
}
