using System.Text;
using Mop.Core.Cleaning;

namespace Mop.Tests.Cleaning;

public class ConfigFileEditorTests
{
    [Fact]
    public void Json_key_is_removed_and_siblings_stay()
    {
        using var box = new Sandbox();
        var path = box.File("Preferences");
        File.WriteAllText(path, """{"net":{"servers":[1,2],"keep":true},"other":1}""");

        Assert.True(ConfigFileEditor.JsonHas(path, "net/servers"));
        Assert.True(ConfigFileEditor.JsonDelete(path, "net/servers"));

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("servers", text, StringComparison.Ordinal);
        Assert.Contains("\"keep\":true", text, StringComparison.Ordinal);
        Assert.False(ConfigFileEditor.JsonHas(path, "net/servers"));
    }

    [Fact]
    public void Json_wildcard_matches_every_key_at_that_level()
    {
        using var box = new Sandbox();
        var path = box.File("Local State");
        File.WriteAllText(path, """{"profile":{"info_cache":{"Default":{"gaia_id":"1","name":"a"},"Profile 1":{"gaia_id":"2"}}}}""");

        Assert.True(ConfigFileEditor.JsonDelete(path, "profile/info_cache/*/gaia_id"));

        var text = File.ReadAllText(path);
        Assert.DoesNotContain("gaia_id", text, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"a\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_json_is_left_untouched()
    {
        using var box = new Sandbox();
        var path = box.File("bad.json");
        File.WriteAllText(path, "{ not json");
        Assert.False(ConfigFileEditor.JsonDelete(path, "a"));
        Assert.Equal("{ not json", File.ReadAllText(path));
    }

    [Fact]
    public void Ini_parameter_is_removed_and_comments_and_bom_are_kept()
    {
        using var box = new Sandbox();
        var path = box.File("vlcrc");
        File.WriteAllText(path, "; settings\r\n[recent]\r\nlist=a.mp4\r\nkeep=1\r\n[other]\r\nlist=x\r\n", new UTF8Encoding(true));

        Assert.True(ConfigFileEditor.IniDelete(path, "recent", "list"));

        var bytes = File.ReadAllBytes(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Equal("; settings\r\n[recent]\r\nkeep=1\r\n[other]\r\nlist=x\r\n", Encoding.UTF8.GetString(bytes[3..]));
    }

    [Fact]
    public void Ini_section_is_removed_entirely()
    {
        using var box = new Sandbox();
        var path = box.File("app.ini");
        File.WriteAllText(path, "[a]\nx=1\n[mru]\n1=c:\\doc.txt\n2=d.txt\n[b]\ny=2\n");

        Assert.True(ConfigFileEditor.IniDelete(path, "mru", null));
        Assert.Equal("[a]\nx=1\n[b]\ny=2\n", File.ReadAllText(path));
    }
}
