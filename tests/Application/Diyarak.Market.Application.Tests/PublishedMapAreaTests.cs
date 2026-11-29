using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class PublishedMapAreaTests
{
    [Fact]
    public void Valid_area_returns_true()
    {
        var area = new PublishedMapArea(33.0, 36.0, 34.0, 37.0);
        Assert.True(area.IsValid);
    }

    [Fact]
    public void GridDegrees_is_0_004()
    {
        Assert.Equal(0.004, PublishedMapArea.GridDegrees);
    }

    [Fact]
    public void MaximumSpanDegrees_is_8()
    {
        Assert.Equal(8.0, PublishedMapArea.MaximumSpanDegrees);
    }

    [Fact]
    public void South_greater_than_north_is_invalid()
    {
        var area = new PublishedMapArea(35.0, 36.0, 34.0, 37.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void South_equal_to_north_is_invalid()
    {
        var area = new PublishedMapArea(34.0, 36.0, 34.0, 37.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void West_greater_than_east_is_invalid()
    {
        var area = new PublishedMapArea(33.0, 37.0, 34.0, 36.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void West_equal_to_east_is_invalid()
    {
        var area = new PublishedMapArea(33.0, 36.0, 34.0, 36.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void Latitude_span_exceeding_maximum_is_invalid()
    {
        var area = new PublishedMapArea(30.0, 36.0, 39.0, 37.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void Longitude_span_exceeding_maximum_is_invalid()
    {
        var area = new PublishedMapArea(33.0, 30.0, 34.0, 39.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void Span_exactly_at_maximum_is_valid()
    {
        var area = new PublishedMapArea(30.0, 30.0, 38.0, 38.0);
        Assert.True(area.IsValid);
    }

    [Theory]
    [InlineData(double.NaN, 36.0, 34.0, 37.0)]
    [InlineData(33.0, double.NaN, 34.0, 37.0)]
    [InlineData(33.0, 36.0, double.NaN, 37.0)]
    [InlineData(33.0, 36.0, 34.0, double.NaN)]
    [InlineData(double.PositiveInfinity, 36.0, 34.0, 37.0)]
    [InlineData(double.NegativeInfinity, 36.0, 34.0, 37.0)]
    public void Non_finite_coordinates_are_invalid(double south, double west, double north, double east)
    {
        var area = new PublishedMapArea(south, west, north, east);
        Assert.False(area.IsValid);
    }

    [Theory]
    [InlineData(-91.0, 36.0, 34.0, 37.0)]
    [InlineData(33.0, 36.0, 91.0, 37.0)]
    [InlineData(33.0, -181.0, 34.0, 37.0)]
    [InlineData(33.0, 36.0, 34.0, 181.0)]
    public void Out_of_range_coordinates_are_invalid(double south, double west, double north, double east)
    {
        var area = new PublishedMapArea(south, west, north, east);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void Boundary_coordinates_are_valid()
    {
        var area = new PublishedMapArea(-90.0, -180.0, -83.0, -173.0);
        Assert.True(area.IsValid);
    }
}
