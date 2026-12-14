using Mop.Core.Formatting;
using Mop.Core.Localization;

namespace Mop.Tests;

[Collection(nameof(LanguageState))]
public class ByteSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1,5 KB")]
    [InlineData(412L * 1024 * 1024, "412 MB")]
    [InlineData(3_650_722_201L, "3,4 GB")]
    public void Turkish_uses_decimal_comma(long bytes, string expected)
    {
        Loc.SetLanguage("tr");
        Assert.Equal(expected, ByteSize.Format(bytes));
    }

    [Fact]
    public void English_uses_decimal_point()
    {
        Loc.SetLanguage("en");
        Assert.Equal("1.5 KB", ByteSize.Format(1536));
        Assert.Equal("12,345", ByteSize.Count(12345));
    }
}

/// <summary>Loc'un dil durumu paylaşıldığı için dili değiştiren testler sırayla çalışır.</summary>
[CollectionDefinition(nameof(LanguageState), DisableParallelization = true)]
public sealed class LanguageState;
