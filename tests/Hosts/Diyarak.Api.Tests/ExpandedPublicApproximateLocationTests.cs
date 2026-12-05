using Diyarak.Api.Market;
using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ExpandedPublicApproximateLocationTests
{
    [Fact]
    public void Snap_zero_coordinate_stays_zero()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(0.0, 0.0));
        Assert.NotNull(result);
        Assert.Equal(0.0, result.Latitude);
        Assert.Equal(0.0, result.Longitude);
    }

    [Fact]
    public void Snap_exact_grid_multiple_is_idempotent()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(33.512, 36.296));
        Assert.NotNull(result);
        Assert.Equal(33.512, result.Latitude);
        Assert.Equal(36.296, result.Longitude);
    }

    [Fact]
    public void Snap_rounds_midpoint_away_from_zero()
    {
        // 33.514 / 0.004 = 8378.5 → rounds to 8379 → 8379 * 0.004 = 33.516
        var result = PublicApproximateLocation.From(new GeoCoordinate(33.514, 36.290));
        Assert.NotNull(result);
        Assert.Equal(33.516, result.Latitude);
    }

    [Fact]
    public void Snap_negative_coordinate()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(-33.513, -36.291));
        Assert.NotNull(result);
        // Snap must produce grid-aligned values
        double latGrid = result.Latitude / PublicApproximateLocation.GridDegrees;
        Assert.Equal(Math.Round(latGrid), latGrid, 1);
    }

    [Fact]
    public void Snap_large_latitude_near_pole()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(89.999, 0.0));
        Assert.NotNull(result);
        Assert.True(result.Latitude >= 89.996 && result.Latitude <= 90.0);
    }

    [Fact]
    public void Snap_large_negative_longitude()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(0.0, -179.999));
        Assert.NotNull(result);
        Assert.True(result.Longitude <= -179.996);
    }

    [Fact]
    public void Radius_always_500()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(50.0, 10.0));
        Assert.NotNull(result);
        Assert.Equal(PublicApproximateLocation.DisplayRadiusMeters, result.RadiusMeters);
        Assert.Equal(500, PublicApproximateLocation.DisplayRadiusMeters);
    }

    [Fact]
    public void Result_has_three_decimal_places_max()
    {
        var result = PublicApproximateLocation.From(new GeoCoordinate(33.5137, 36.2918));
        Assert.NotNull(result);

        string latStr = result.Latitude.ToString("R");
        int dotIdx = latStr.IndexOf('.');
        if (dotIdx >= 0)
            Assert.True(latStr.Length - dotIdx - 1 <= 3,
                $"Latitude {latStr} has more than 3 decimal places");
    }

    [Fact]
    public void Different_inputs_within_same_grid_cell_snap_to_same_point()
    {
        var a = PublicApproximateLocation.From(new GeoCoordinate(33.5131, 36.2919));
        var b = PublicApproximateLocation.From(new GeoCoordinate(33.5138, 36.2921));
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(a.Latitude, b.Latitude);
        Assert.Equal(a.Longitude, b.Longitude);
    }

    [Fact]
    public void Different_grid_cells_produce_different_results()
    {
        var a = PublicApproximateLocation.From(new GeoCoordinate(33.510, 36.290));
        var b = PublicApproximateLocation.From(new GeoCoordinate(33.520, 36.300));
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.True(a.Latitude != b.Latitude || a.Longitude != b.Longitude);
    }

    [Fact]
    public void Snap_syrian_capital_coordinates()
    {
        // Damascus ~33.5138, ~36.2765
        var result = PublicApproximateLocation.From(new GeoCoordinate(33.5138, 36.2765));
        Assert.NotNull(result);
        // Should be close but grid-aligned
        Assert.InRange(result.Latitude, 33.0, 34.0);
        Assert.InRange(result.Longitude, 36.0, 37.0);
    }

    [Fact]
    public void Record_equality()
    {
        var a = new PublicApproximateLocation(33.512, 36.292, 500);
        var b = new PublicApproximateLocation(33.512, 36.292, 500);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality_different_latitude()
    {
        var a = new PublicApproximateLocation(33.512, 36.292, 500);
        var b = new PublicApproximateLocation(33.516, 36.292, 500);
        Assert.NotEqual(a, b);
    }
}
