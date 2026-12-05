namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedCountryCodeTests
{
    [Fact]
    public void Syria_constant()
    {
        Assert.Equal("SY", CountryCode.Syria.Value);
    }

    [Fact]
    public void Create_normalizes_to_upper()
    {
        var code = CountryCode.Create("sy");
        Assert.Equal("SY", code.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        var code = CountryCode.Create("  DE  ");
        Assert.Equal("DE", code.Value);
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => CountryCode.Create(null!));
    }

    [Fact]
    public void Create_rejects_empty()
    {
        Assert.ThrowsAny<ArgumentException>(() => CountryCode.Create(""));
    }

    [Fact]
    public void Create_rejects_single_letter()
    {
        Assert.Throws<ArgumentException>(() => CountryCode.Create("A"));
    }

    [Fact]
    public void Create_rejects_three_letters()
    {
        Assert.Throws<ArgumentException>(() => CountryCode.Create("SYR"));
    }

    [Fact]
    public void Create_rejects_digits()
    {
        Assert.Throws<ArgumentException>(() => CountryCode.Create("12"));
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("US", CountryCode.Create("us").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        var a = CountryCode.Create("sy");
        var b = CountryCode.Create("SY");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality()
    {
        var a = CountryCode.Create("SY");
        var b = CountryCode.Create("DE");
        Assert.NotEqual(a, b);
    }
}

public sealed class ExpandedLanguageCodeTests
{
    [Fact]
    public void Create_two_letter_code()
    {
        var code = LanguageCode.Create("ar");
        Assert.Equal("ar", code.Value);
    }

    [Fact]
    public void Create_three_letter_code()
    {
        var code = LanguageCode.Create("ara");
        Assert.Equal("ara", code.Value);
    }

    [Fact]
    public void Create_with_subtag()
    {
        var code = LanguageCode.Create("ar-SY");
        Assert.Equal("ar-SY", code.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        var code = LanguageCode.Create("  en  ");
        Assert.Equal("en", code.Value);
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => LanguageCode.Create(null!));
    }

    [Fact]
    public void Create_rejects_empty()
    {
        Assert.ThrowsAny<ArgumentException>(() => LanguageCode.Create(""));
    }

    [Fact]
    public void Create_rejects_single_letter()
    {
        Assert.Throws<ArgumentException>(() => LanguageCode.Create("a"));
    }

    [Fact]
    public void Create_rejects_digits_only()
    {
        Assert.Throws<ArgumentException>(() => LanguageCode.Create("12"));
    }

    [Fact]
    public void Create_rejects_empty_subtag()
    {
        Assert.Throws<ArgumentException>(() => LanguageCode.Create("ar-"));
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("en", LanguageCode.Create("en").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        var a = LanguageCode.Create("ar");
        var b = LanguageCode.Create("ar");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality()
    {
        var a = LanguageCode.Create("ar");
        var b = LanguageCode.Create("en");
        Assert.NotEqual(a, b);
    }
}
