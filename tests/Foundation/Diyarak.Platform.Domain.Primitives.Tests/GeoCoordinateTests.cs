namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class GeoCoordinateTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, 180)]
    [InlineData(-90, -180)]
    [InlineData(33.5138, 36.2765)]
    public void Constructor_accepts_valid_coordinates(double lat, double lon)
    {
        var coord = new GeoCoordinate(lat, lon);
        Assert.Equal(lat, coord.Latitude);
        Assert.Equal(lon, coord.Longitude);
    }

    [Theory]
    [InlineData(90.1, 0)]
    [InlineData(-91, 0)]
    [InlineData(0, 180.1)]
    [InlineData(0, -181)]
    public void Constructor_rejects_out_of_range(double lat, double lon)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(lat, lon));
    }

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(0, double.NegativeInfinity)]
    public void Constructor_rejects_non_finite(double lat, double lon)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(lat, lon));
    }

    [Fact]
    public void ToString_formats_latitude_comma_longitude()
    {
        var coord = new GeoCoordinate(33.5138, 36.2765);
        Assert.Equal("33.5138,36.2765", coord.ToString());
    }

    [Fact]
    public void Struct_equality()
    {
        var a = new GeoCoordinate(33.5, 36.0);
        var b = new GeoCoordinate(33.5, 36.0);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Struct_inequality()
    {
        var a = new GeoCoordinate(33.5, 36.0);
        var b = new GeoCoordinate(34.0, 36.0);
        Assert.NotEqual(a, b);
    }
}
