namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedPercentageTests
{
    [Fact]
    public void Zero_percentage_is_valid()
    {
        var p = new Percentage(0m);
        Assert.Equal(0m, p.Value);
        Assert.Equal(0m, p.AsFraction);
    }

    [Fact]
    public void Hundred_percentage_is_valid()
    {
        var p = new Percentage(100m);
        Assert.Equal(100m, p.Value);
        Assert.Equal(1m, p.AsFraction);
    }

    [Fact]
    public void AsFraction_for_half()
    {
        Assert.Equal(0.5m, new Percentage(50m).AsFraction);
    }

    [Fact]
    public void ToString_includes_percent_sign()
    {
        Assert.Equal("25%", new Percentage(25m).ToString());
    }

    [Fact]
    public void ToString_zero()
    {
        Assert.Equal("0%", new Percentage(0m).ToString());
    }

    [Fact]
    public void ToString_decimal_value()
    {
        Assert.Equal("12.5%", new Percentage(12.5m).ToString());
    }

    [Fact]
    public void Struct_equality()
    {
        Assert.Equal(new Percentage(33m), new Percentage(33m));
    }

    [Fact]
    public void Struct_inequality()
    {
        Assert.NotEqual(new Percentage(33m), new Percentage(34m));
    }

    [Fact]
    public void Negative_value_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Percentage(-0.01m));
    }

    [Fact]
    public void Above_100_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Percentage(100.01m));
    }

    [Fact]
    public void Default_struct_has_zero_value()
    {
        Percentage p = default;
        Assert.Equal(0m, p.Value);
        Assert.Equal(0m, p.AsFraction);
    }
}
