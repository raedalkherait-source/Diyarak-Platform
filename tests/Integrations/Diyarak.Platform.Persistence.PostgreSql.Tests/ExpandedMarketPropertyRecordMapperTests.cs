using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Xunit;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class ExpandedMarketPropertyRecordMapperTests
{
    [Fact]
    public void Round_trip_preserves_minimal_property_with_all_nulls()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);

        Assert.Equal(original.Id, restored.Id);
        Assert.Equal(PropertyCategory.House, restored.Category);
        Assert.Null(restored.LivingArea);
        Assert.Null(restored.UsableArea);
        Assert.Null(restored.TotalRooms);
        Assert.Null(restored.BedroomCount);
        Assert.Null(restored.BathroomCount);
        Assert.Null(restored.FurnishingQuality);
        Assert.Null(restored.ConstructionYear);
        Assert.Null(restored.CommercialSubtype);
        Assert.Null(restored.SalesArea);
        Assert.Null(restored.TotalArea);
        Assert.Null(restored.ParkingSpaceCount);
        Assert.Null(restored.LegalTitleType);
        Assert.Null(restored.FinishingLevel);
        Assert.Null(restored.FloorNumber);
        Assert.Null(restored.BuildingFloorCount);
        Assert.Empty(restored.Features);
    }

    [Fact]
    public void Round_trip_preserves_negative_floor_number()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.Apartment,
            new PropertyAddress(null, null, null, "Aleppo",
                governorate: SyrianGovernorate.Aleppo),
            floorNumber: -3);

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);

        Assert.Equal(-3, restored.FloorNumber);
    }

    [Fact]
    public void Round_trip_preserves_dunum_area_unit()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.Plot,
            new PropertyAddress(null, null, null, "Homs"),
            livingArea: new Area(5m, AreaUnit.Dunum));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);

        Assert.Equal(5m, restored.LivingArea!.Value.Value);
        Assert.Equal(AreaUnit.Dunum, restored.LivingArea.Value.Unit);
    }

    [Fact]
    public void Round_trip_preserves_all_syrian_fields()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.Apartment,
            new PropertyAddress(null, null, null, "Latakia",
                new GeoCoordinate(35.52, 35.78),
                SyrianGovernorate.Latakia, "Center"),
            legalTitleType: LegalTitleType.GreenTitleDeed,
            finishingLevel: FinishingLevel.Unfinished,
            floorNumber: 5,
            buildingFloorCount: 10,
            ownerUserId: Guid.NewGuid());

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);

        Assert.Equal(SyrianGovernorate.Latakia, restored.Address.Governorate);
        Assert.Equal("Center", restored.Address.District);
        Assert.Equal(LegalTitleType.GreenTitleDeed, restored.LegalTitleType);
        Assert.Equal(FinishingLevel.Unfinished, restored.FinishingLevel);
        Assert.Equal(5, restored.FloorNumber);
        Assert.Equal(10, restored.BuildingFloorCount);
    }

    [Fact]
    public void Round_trip_preserves_version()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);

        Assert.Equal(original.Version, record.Version);

        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);
        Assert.Equal(original.Version, restored.Version);
    }

    [Fact]
    public void ToDomain_rejects_partial_location_latitude_only()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        record.Latitude = 33.5;
        record.Longitude = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketPropertyRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_partial_location_longitude_only()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        record.Latitude = null;
        record.Longitude = 36.3;

        Assert.Throws<InvalidOperationException>(() =>
            MarketPropertyRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_partial_living_area_value_without_unit()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        record.LivingAreaValue = 100m;
        record.LivingAreaUnit = null;

        Assert.Throws<InvalidOperationException>(() =>
            MarketPropertyRecordMapper.ToDomain(record));
    }

    [Fact]
    public void ToDomain_rejects_partial_living_area_unit_without_value()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        record.LivingAreaValue = null;
        record.LivingAreaUnit = (int)AreaUnit.SquareMeter;

        Assert.Throws<InvalidOperationException>(() =>
            MarketPropertyRecordMapper.ToDomain(record));
    }

    [Fact]
    public void Round_trip_preserves_empty_features_array()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.House,
            new PropertyAddress(null, null, null, "Damascus"));

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        Assert.Empty(record.Features);

        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);
        Assert.Empty(restored.Features);
    }

    [Fact]
    public void Round_trip_preserves_multiple_features()
    {
        var original = new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.Apartment,
            new PropertyAddress(null, null, null, "Damascus"),
            features: [PropertyFeature.Elevator, PropertyFeature.FittedKitchen, PropertyFeature.GeneratorSubscription]);

        MarketPropertyRecord record = MarketPropertyRecordMapper.FromDomain(original);
        MarketProperty restored = MarketPropertyRecordMapper.ToDomain(record);

        Assert.Equal(original.Features.Order(), restored.Features.Order());
        Assert.Equal(3, restored.Features.Count);
    }
}
