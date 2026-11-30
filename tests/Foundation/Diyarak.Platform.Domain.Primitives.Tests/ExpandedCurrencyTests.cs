namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedCurrencyTests
{
    [Fact]
    public void TryCreate_valid_returns_true()
    {
        bool result = Currency.TryCreate("usd", out Currency? currency);

        Assert.True(result);
        Assert.NotNull(currency);
        Assert.Equal("USD", currency.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("US")]
    [InlineData("ABCD")]
    [InlineData("1AB")]
    public void TryCreate_invalid_returns_false(string? code)
    {
        Assert.False(Currency.TryCreate(code, out Currency? currency));
        Assert.Null(currency);
    }

    [Fact]
    public void Usd_static_is_available()
    {
        Assert.Equal("USD", Currency.Usd.Code);
    }

    [Fact]
    public void Eur_static_is_available()
    {
        Assert.Equal("EUR", Currency.Eur.Code);
    }

    [Fact]
    public void ToString_returns_code()
    {
        Assert.Equal("SYP", Currency.Syp.ToString());
    }

    [Fact]
    public void Create_null_throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => Currency.Create(null!));
    }

    [Fact]
    public void Create_whitespace_only_throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => Currency.Create("   "));
    }

    [Fact]
    public void TryCreate_trims_whitespace()
    {
        Assert.True(Currency.TryCreate(" eur ", out Currency? currency));
        Assert.Equal("EUR", currency!.Code);
    }
}
