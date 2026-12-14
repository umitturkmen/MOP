using Mop.Core.Localization;

namespace Mop.Tests;

[Collection(nameof(LanguageState))]
public class LocTests
{
    [Fact]
    public void All_languages_have_the_same_keys()
    {
        var english = Loc.Keys("en").ToHashSet();
        foreach (var language in Loc.Supported)
            Assert.Equal(english.Order(), Loc.Keys(language).Order());
    }

    [Fact]
    public void Missing_key_falls_back_to_the_key_itself()
    {
        Loc.SetLanguage("tr");
        Assert.Equal("no.such.key", Loc.T("no.such.key"));
    }

    [Fact]
    public void Turkish_and_English_texts_differ()
    {
        Loc.SetLanguage("tr");
        var tr = Loc.T("nav.settings");
        Loc.SetLanguage("en");
        Assert.Equal("Ayarlar", tr);
        Assert.Equal("Settings", Loc.T("nav.settings"));
    }

    [Theory]
    [InlineData("tr", "tr")]
    [InlineData("en", "en")]
    public void Saved_preference_wins(string saved, string expected) => Assert.Equal(expected, Loc.Resolve(saved));

    [Fact]
    public void Unknown_language_is_not_used() => Assert.Contains(Loc.Resolve("xx"), Loc.Supported);
}
