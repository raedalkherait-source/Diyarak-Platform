namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class LanguageCodeTests
{
    [Theory]
    [InlineData("ar")]
    [InlineData("en")]
    [InlineData("ar-SY")]
    [InlineData("en-US")]
    [InlineData("zh-Hant-TW")]
    public void Create_accepts_valid_codes(string code)
    {
        LanguageCode result = LanguageCode.Create(code);
        Assert.Equal(code, result.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        LanguageCode result = LanguageCode.Create("  ar  ");
        Assert.Equal("ar", result.Value);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("1234")]
    [InlineData("ar_SY")]
    [InlineData("ar-")]
    [InlineData("-ar")]
    public void Create_rejects_invalid_codes(string code)
    {
        Assert.Throws<ArgumentException>(() => LanguageCode.Create(code));
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => LanguageCode.Create(null!));
    }

    [Fact]
    public void Create_rejects_whitespace()
    {
        Assert.ThrowsAny<ArgumentException>(() => LanguageCode.Create("   "));
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("ar", LanguageCode.Create("ar").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        Assert.Equal(LanguageCode.Create("ar"), LanguageCode.Create("ar"));
    }

    [Fact]
    public void Record_inequality()
    {
        Assert.NotEqual(LanguageCode.Create("ar"), LanguageCode.Create("en"));
    }
}
