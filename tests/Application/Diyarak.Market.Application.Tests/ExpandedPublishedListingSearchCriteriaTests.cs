using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedPublishedListingSearchCriteriaTests
{
    [Fact]
    public void MapArea_valid_for_syria_bounds()
    {
        var area = new PublishedMapArea(32.0, 35.0, 37.0, 42.0);
        Assert.True(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_when_south_greater_than_north()
    {
        var area = new PublishedMapArea(37.0, 35.0, 32.0, 42.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_when_west_greater_than_east()
    {
        var area = new PublishedMapArea(32.0, 42.0, 37.0, 35.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_when_span_exceeds_maximum()
    {
        var area = new PublishedMapArea(30.0, 35.0, 39.0, 42.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_valid_at_exactly_maximum_span()
    {
        var area = new PublishedMapArea(30.0, 35.0, 30.0 + PublishedMapArea.MaximumSpanDegrees, 35.0 + PublishedMapArea.MaximumSpanDegrees);
        Assert.True(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_when_south_equals_north()
    {
        var area = new PublishedMapArea(33.0, 36.0, 33.0, 37.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_when_west_equals_east()
    {
        var area = new PublishedMapArea(32.0, 36.0, 33.0, 36.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_for_nan()
    {
        var area = new PublishedMapArea(double.NaN, 35.0, 37.0, 42.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_for_infinity()
    {
        var area = new PublishedMapArea(double.NegativeInfinity, 35.0, 37.0, 42.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_for_latitude_out_of_range()
    {
        var area = new PublishedMapArea(-91, 35.0, 37.0, 42.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_invalid_for_longitude_out_of_range()
    {
        var area = new PublishedMapArea(32.0, 181.0, 37.0, 182.0);
        Assert.False(area.IsValid);
    }

    [Fact]
    public void MapArea_grid_degrees_constant()
    {
        Assert.Equal(0.004, PublishedMapArea.GridDegrees);
    }

    [Fact]
    public void MapArea_maximum_span_degrees_constant()
    {
        Assert.Equal(8.0, PublishedMapArea.MaximumSpanDegrees);
    }

    [Fact]
    public void SearchCriteria_defaults_all_null()
    {
        var criteria = new PublishedListingSearchCriteria();
        Assert.Null(criteria.TransactionIntents);
        Assert.Null(criteria.Price);
        Assert.Null(criteria.Property);
        Assert.Null(criteria.PublishedAfter);
        Assert.Null(criteria.PublisherUserId);
        Assert.Null(criteria.MapArea);
    }

    [Fact]
    public void SearchCriteria_with_expression_preserves_values()
    {
        var original = new PublishedListingSearchCriteria(
            TransactionIntents: [TransactionIntent.Sell]);
        var modified = original with { PublisherUserId = Guid.NewGuid() };

        Assert.NotNull(modified.TransactionIntents);
        Assert.Single(modified.TransactionIntents!);
        Assert.NotNull(modified.PublisherUserId);
        Assert.Null(modified.MapArea);
    }

    [Fact]
    public void PriceSearchCriteria_preserves_all_fields()
    {
        var currency = Currency.TryCreate("SYP", out var c) ? c : null;
        var price = new PublishedListingPriceSearchCriteria(100m, 500m, currency);
        Assert.Equal(100m, price.Minimum);
        Assert.Equal(500m, price.Maximum);
        Assert.NotNull(price.Currency);
    }

    [Fact]
    public void PropertySearchCriteria_preserves_all_filters()
    {
        var prop = new PublishedPropertySearchCriteria(
            Categories: [PropertyCategory.Apartment, PropertyCategory.House],
            LegalTitleTypes: [LegalTitleType.GreenTitleDeed],
            FinishingLevels: [FinishingLevel.Deluxe, FinishingLevel.SuperDeluxe],
            FloorNumber: new PublishedIntegerRange(1, 10));

        Assert.Equal(2, prop.Categories!.Count);
        Assert.Single(prop.LegalTitleTypes!);
        Assert.Equal(2, prop.FinishingLevels!.Count);
        Assert.Equal(1, prop.FloorNumber!.Minimum);
        Assert.Equal(10, prop.FloorNumber.Maximum);
    }

    [Fact]
    public void LocationSearchCriteria_with_governorates()
    {
        var loc = new PublishedPropertyLocationSearchCriteria(
            "Damascus", null,
            Governorates: [SyrianGovernorate.Damascus, SyrianGovernorate.RifDimashq],
            District: "المزة");

        Assert.Equal("Damascus", loc.City);
        Assert.Equal(2, loc.Governorates!.Count);
        Assert.Equal("المزة", loc.District);
    }

    [Fact]
    public void MapArea_small_valid_area()
    {
        var area = new PublishedMapArea(33.510, 36.290, 33.520, 36.300);
        Assert.True(area.IsValid);
    }

    [Fact]
    public void MapArea_boundary_latitude_values()
    {
        var area = new PublishedMapArea(-90, 0, -82, 8);
        Assert.True(area.IsValid);

        var area2 = new PublishedMapArea(82, 0, 90, 8);
        Assert.True(area2.IsValid);
    }
}
