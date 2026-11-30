namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedMoneyTests
{
    [Fact]
    public void Null_currency_throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Money(10m, null!));
    }

    [Fact]
    public void Zero_creates_zero_amount()
    {
        Money zero = Money.Zero(Currency.Syp);

        Assert.Equal(0m, zero.Amount);
        Assert.Equal(Currency.Syp, zero.Currency);
    }

    [Fact]
    public void Multiply_scales_amount()
    {
        Money result = new Money(10m, Currency.Usd) * 2.5m;

        Assert.Equal(25m, result.Amount);
        Assert.Equal(Currency.Usd, result.Currency);
    }

    [Fact]
    public void Divide_splits_amount()
    {
        Money result = new Money(10m, Currency.Usd) / 4m;

        Assert.Equal(2.5m, result.Amount);
    }

    [Fact]
    public void LessThan_compares()
    {
        Assert.True(new Money(5m, Currency.Syp) < new Money(10m, Currency.Syp));
        Assert.False(new Money(10m, Currency.Syp) < new Money(5m, Currency.Syp));
    }

    [Fact]
    public void GreaterThan_compares()
    {
        Assert.True(new Money(10m, Currency.Syp) > new Money(5m, Currency.Syp));
    }

    [Fact]
    public void LessThanOrEqual_compares()
    {
        Assert.True(new Money(5m, Currency.Syp) <= new Money(5m, Currency.Syp));
        Assert.True(new Money(4m, Currency.Syp) <= new Money(5m, Currency.Syp));
    }

    [Fact]
    public void GreaterThanOrEqual_compares()
    {
        Assert.True(new Money(5m, Currency.Syp) >= new Money(5m, Currency.Syp));
        Assert.True(new Money(6m, Currency.Syp) >= new Money(5m, Currency.Syp));
    }

    [Fact]
    public void CompareTo_different_currency_throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => new Money(1m, Currency.Syp).CompareTo(new Money(1m, Currency.Usd)));
    }

    [Fact]
    public void Subtract_different_currency_throws()
    {
        Assert.Throws<InvalidOperationException>(
            () => _ = new Money(10m, Currency.Syp) - new Money(5m, Currency.Eur));
    }

    [Fact]
    public void ToString_includes_amount_and_code()
    {
        Assert.Equal("12.5 SYP", new Money(12.5m, Currency.Syp).ToString());
    }

    [Fact]
    public void Round_negative_decimals_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Money(1.5m, Currency.Syp).Round(-1));
    }
}
