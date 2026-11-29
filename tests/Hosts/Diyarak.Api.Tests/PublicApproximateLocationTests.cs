using Xunit;
using Diyarak.Api.Market;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Api.Tests;

public sealed class PublicApproximateLocationTests
{
    [Fact]
    public void Returns_null_for_null_coordinate()
    {
        Assert.Null(PublicApproximateLocation.From(null));
    }

    [Fact]
    public void Snaps_coordinate_to_grid()
    {
        var coordinate = new GeoCoordinate(33.5131, 36.2919);
        PublicApproximateLocation? result = PublicApproximateLocation.From(coordinate);

        Assert.NotNull(result);
        Assert.NotEqual(33.5131, result.Latitude);
        Assert.NotEqual(36.2919, result.Longitude);

        double latRemainder = result.Latitude % PublicApproximateLocation.GridDegrees;
        Assert.True(Math.Abs(latRemainder) < 0.0001 || Math.Abs(Math.Abs(latRemainder) - PublicApproximateLocation.GridDegrees) < 0.0001);
    }

    [Fact]
    public void Display_radius_is_500_meters()
    {
        var coordinate = new GeoCoordinate(33.5, 36.3);
        PublicApproximateLocation? result = PublicApproximateLocation.From(coordinate);

        Assert.NotNull(result);
        Assert.Equal(500, result.RadiusMeters);
    }

    [Fact]
    public void Grid_degrees_is_0_004()
    {
        Assert.Equal(0.004, PublicApproximateLocation.GridDegrees);
    }

    [Fact]
    public void Already_snapped_coordinate_stays_the_same()
    {
        var coordinate = new GeoCoordinate(33.512, 36.292);
        PublicApproximateLocation? result = PublicApproximateLocation.From(coordinate);

        Assert.NotNull(result);
        Assert.Equal(33.512, result.Latitude);
        Assert.Equal(36.292, result.Longitude);
    }

    [Fact]
    public void Snapping_rounds_to_three_decimal_places()
    {
        var coordinate = new GeoCoordinate(33.5139, 36.2901);
        PublicApproximateLocation? result = PublicApproximateLocation.From(coordinate);

        Assert.NotNull(result);
        string latStr = result.Latitude.ToString("G");
        int dotIndex = latStr.IndexOf('.');
        if (dotIndex >= 0)
            Assert.True(latStr.Length - dotIndex - 1 <= 3);
    }
}
