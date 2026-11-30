namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ExpandedGuardTests
{
    [Fact]
    public void NotNull_returns_value_when_present()
    {
        string input = "hello";
        string result = Guard.NotNull(input, "input");

        Assert.Equal("hello", result);
    }

    [Fact]
    public void NotNullOrWhiteSpace_returns_value_when_present()
    {
        string result = Guard.NotNullOrWhiteSpace("hello", "p");

        Assert.Equal("hello", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NotNullOrWhiteSpace_rejects_empty(string? value)
    {
        Assert.Throws<ArgumentException>(
            () => Guard.NotNullOrWhiteSpace(value, "p"));
    }

    [Fact]
    public void NotNegative_returns_zero()
    {
        Assert.Equal(0m, Guard.NotNegative(0m, "p"));
    }

    [Fact]
    public void NotNegative_returns_positive()
    {
        Assert.Equal(100.5m, Guard.NotNegative(100.5m, "p"));
    }

    [Fact]
    public void NotNegative_rejects_negative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Guard.NotNegative(-0.01m, "p"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void InRange_accepts_valid(int value)
    {
        Assert.Equal(value, Guard.InRange(value, 1, 10, "p"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public void InRange_rejects_out_of_range(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Guard.InRange(value, 1, 10, "p"));
    }
}
