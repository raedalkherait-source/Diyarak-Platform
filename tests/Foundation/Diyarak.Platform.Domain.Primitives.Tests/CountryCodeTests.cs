namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class CountryCodeTests
{
    [Theory]
    [InlineData("SY")]
    [InlineData("US")]
    [InlineData("DE")]
    public void Create_accepts_valid_codes(string code)
    {
        CountryCode result = CountryCode.Create(code);
        Assert.Equal(code, result.Value);
    }

    [Fact]
    public void Create_normalizes_to_uppercase()
    {
        CountryCode result = CountryCode.Create("sy");
        Assert.Equal("SY", result.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        CountryCode result = CountryCode.Create("  SY  ");
        Assert.Equal("SY", result.Value);
    }

    [Theory]
    [InlineData("S")]
    [InlineData("SYR")]
    [InlineData("12")]
    [InlineData("S1")]
    public void Create_rejects_invalid_codes(string code)
    {
        Assert.Throws<ArgumentException>(() => CountryCode.Create(code));
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => CountryCode.Create(null!));
    }

    [Fact]
    public void Syria_constant()
    {
        Assert.Equal("SY", CountryCode.Syria.Value);
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("SY", CountryCode.Create("SY").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        Assert.Equal(CountryCode.Create("SY"), CountryCode.Syria);
    }

    [Fact]
    public void Record_inequality()
    {
        Assert.NotEqual(CountryCode.Create("US"), CountryCode.Syria);
    }
}
