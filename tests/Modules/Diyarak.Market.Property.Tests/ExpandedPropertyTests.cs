using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Market.Property.Tests;

public sealed class ExpandedPropertyTests
{
    private static PropertyAddress Addr() => new("شارع", "1", "10000", "دمشق");

    [Fact]
    public void InitialVersion_is_1() => Assert.Equal(1, Property.InitialVersion);

    [Fact]
    public void MinimumFloorNumber_is_minus_5() => Assert.Equal(-5, Property.MinimumFloorNumber);

    [Fact]
    public void MaximumFloorNumber_is_200() => Assert.Equal(200, Property.MaximumFloorNumber);

    [Theory]
    [InlineData(PropertyCategory.Apartment)]
    [InlineData(PropertyCategory.House)]
    [InlineData(PropertyCategory.Plot)]
    [InlineData(PropertyCategory.InvestmentProperty)]
    [InlineData(PropertyCategory.GarageOrParkingSpace)]
    [InlineData(PropertyCategory.CommercialProperty)]
    public void All_categories_are_accepted(PropertyCategory category)
    {
        var property = new Property(Guid.NewGuid(), category, Addr());
        Assert.Equal(category, property.Category);
    }

    [Theory]
    [InlineData(LegalTitleType.GreenTitleDeed)]
    [InlineData(LegalTitleType.AgriculturalTitleDeed)]
    [InlineData(LegalTitleType.TitleDeedShares)]
    [InlineData(LegalTitleType.CourtRuling)]
    [InlineData(LegalTitleType.NotarizedPowerOfAttorney)]
    [InlineData(LegalTitleType.HousingCooperativeAllocation)]
    [InlineData(LegalTitleType.KeyMoneyTenancy)]
    public void All_legal_title_types_are_accepted(LegalTitleType title)
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(), legalTitleType: title);
        Assert.Equal(title, property.LegalTitleType);
    }

    [Theory]
    [InlineData(FinishingLevel.Unfinished)]
    [InlineData(FinishingLevel.PartiallyFinished)]
    [InlineData(FinishingLevel.Standard)]
    [InlineData(FinishingLevel.Deluxe)]
    [InlineData(FinishingLevel.SuperDeluxe)]
    public void All_finishing_levels_are_accepted(FinishingLevel level)
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(), finishingLevel: level);
        Assert.Equal(level, property.FinishingLevel);
    }

    [Fact]
    public void Restore_rejects_zero_version()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Property.Restore(Guid.NewGuid(), PropertyCategory.Apartment, Addr(),
                null, null, null, null, null, null, null, null, null, null, null, null, null,
                Guid.NewGuid(), version: 0));
    }

    [Fact]
    public void ReplaceDetails_rejects_commercial_subtype_on_non_commercial()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr());
        Assert.Throws<ArgumentException>(() =>
            property.ReplaceDetails(PropertyCategory.House, Addr(),
                commercialSubtype: CommercialPropertySubtype.Retail));
    }

    [Fact]
    public void ReplaceDetails_accepts_commercial_subtype_on_commercial()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.CommercialProperty, Addr());
        property.ReplaceDetails(PropertyCategory.CommercialProperty, Addr(),
            commercialSubtype: CommercialPropertySubtype.HallOrProduction);
        Assert.Equal(CommercialPropertySubtype.HallOrProduction, property.CommercialSubtype);
    }

    [Fact]
    public void Floor_at_minimum_boundary()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(),
            floorNumber: Property.MinimumFloorNumber, buildingFloorCount: 1);
        Assert.Equal(Property.MinimumFloorNumber, property.FloorNumber);
    }

    [Fact]
    public void Floor_at_maximum_boundary()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(),
            floorNumber: Property.MaximumFloorNumber, buildingFloorCount: Property.MaximumFloorNumber);
        Assert.Equal(Property.MaximumFloorNumber, property.FloorNumber);
    }

    [Fact]
    public void Zero_rooms_accepted()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(),
            totalRooms: 0m, bedroomCount: 0, bathroomCount: 0);
        Assert.Equal(0m, property.TotalRooms);
        Assert.Equal(0, property.BedroomCount);
        Assert.Equal(0, property.BathroomCount);
    }

    [Fact]
    public void Half_rooms_accepted()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(), totalRooms: 2.5m);
        Assert.Equal(2.5m, property.TotalRooms);
    }

    [Fact]
    public void Zero_parking_accepted()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.House, Addr(), parkingSpaceCount: 0);
        Assert.Equal(0, property.ParkingSpaceCount);
    }

    [Fact]
    public void ReplaceDetails_clears_all_optional_fields()
    {
        var property = new Property(Guid.NewGuid(), PropertyCategory.Apartment, Addr(),
            livingArea: new Area(100m, AreaUnit.SquareMeter),
            totalRooms: 4m,
            bedroomCount: 3,
            bathroomCount: 2,
            furnishingQuality: FurnishingQuality.Luxury,
            features: [PropertyFeature.Elevator],
            constructionYear: 2020,
            parkingSpaceCount: 2);

        property.ReplaceDetails(PropertyCategory.Plot, Addr());

        Assert.Null(property.LivingArea);
        Assert.Null(property.TotalRooms);
        Assert.Null(property.BedroomCount);
        Assert.Null(property.BathroomCount);
        Assert.Null(property.FurnishingQuality);
        Assert.Empty(property.Features);
        Assert.Null(property.ConstructionYear);
        Assert.Null(property.ParkingSpaceCount);
    }
}
