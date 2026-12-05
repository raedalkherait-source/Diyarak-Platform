using System.Text.Json;
using Diyarak.Api.Market;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ExpandedMarketPropertyCreateRequestParserTests
{
    [Fact]
    public void Minimal_valid_request_with_only_category_and_city()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" } }
            """);

        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);

        Assert.True(parsed);
        Assert.Equal(PropertyCategory.House, cmd.Category);
        Assert.Equal("Damascus", cmd.Address.City);
        Assert.Null(cmd.LivingArea);
        Assert.Null(cmd.UsableArea);
        Assert.Null(cmd.TotalRooms);
        Assert.Null(cmd.BedroomCount);
        Assert.Null(cmd.BathroomCount);
        Assert.Null(cmd.FurnishingQuality);
        Assert.Null(cmd.Features);
        Assert.Null(cmd.ConstructionYear);
        Assert.Null(cmd.CommercialSubtype);
        Assert.Null(cmd.LegalTitleType);
        Assert.Null(cmd.FinishingLevel);
        Assert.Null(cmd.FloorNumber);
        Assert.Null(cmd.BuildingFloorCount);
    }

    [Fact]
    public void Full_request_with_all_optional_fields()
    {
        using var doc = JsonDocument.Parse("""
            {
              "category": "Apartment",
              "address": {
                "street": "شارع الحمرا",
                "houseNumber": "12A",
                "postalCode": "10100",
                "city": "دمشق",
                "district": "المزة",
                "governorate": "Damascus",
                "location": { "latitude": 33.5, "longitude": 36.3 }
              },
              "livingArea": { "value": 120.5, "unit": "SquareMeter" },
              "usableArea": { "value": 100, "unit": "SquareMeter" },
              "totalRooms": 5.5,
              "bedroomCount": 3,
              "bathroomCount": 2,
              "furnishingQuality": "Upscale",
              "features": ["Elevator", "FittedKitchen"],
              "constructionYear": 2020,
              "lastModernizationYear": 2024,
              "commercialSubtype": "OfficeOrPractice",
              "salesArea": { "value": 50, "unit": "SquareMeter" },
              "totalArea": { "value": 200, "unit": "SquareMeter" },
              "parkingSpaceCount": 2,
              "legalTitleType": "GreenTitleDeed",
              "finishingLevel": "Deluxe",
              "floorNumber": 3,
              "buildingFloorCount": 10
            }
            """);

        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);

        Assert.True(parsed);
        Assert.Equal(PropertyCategory.Apartment, cmd.Category);
        Assert.Equal("شارع الحمرا", cmd.Address.Street);
        Assert.Equal("12A", cmd.Address.HouseNumber);
        Assert.Equal("10100", cmd.Address.PostalCode);
        Assert.Equal(120.5m, cmd.LivingArea!.Value.Value);
        Assert.Equal(AreaUnit.SquareMeter, cmd.LivingArea.Value.Unit);
        Assert.Equal(5.5m, cmd.TotalRooms);
        Assert.Equal(3, cmd.BedroomCount);
        Assert.Equal(2, cmd.BathroomCount);
        Assert.Equal(2020, cmd.ConstructionYear);
        Assert.Equal(2024, cmd.LastModernizationYear);
        Assert.Equal(2, cmd.ParkingSpaceCount);
        Assert.Equal(3, cmd.FloorNumber);
        Assert.Equal(10, cmd.BuildingFloorCount);
    }

    [Fact]
    public void Rejects_non_object_root()
    {
        using var doc = JsonDocument.Parse("[]");
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_missing_category()
    {
        using var doc = JsonDocument.Parse("""{ "address": { "city": "Damascus" } }""");
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_missing_address()
    {
        using var doc = JsonDocument.Parse("""{ "category": "House" }""");
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_non_object_address()
    {
        using var doc = JsonDocument.Parse("""{ "category": "House", "address": "Damascus" }""");
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_negative_area_value()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" },
              "livingArea": { "value": -1, "unit": "SquareMeter" } }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Accepts_zero_area_value()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" },
              "livingArea": { "value": 0, "unit": "SquareMeter" } }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Equal(0m, cmd.LivingArea!.Value.Value);
    }

    [Fact]
    public void Accepts_dunum_area_unit()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "Plot", "address": { "city": "Homs" },
              "totalArea": { "value": 5, "unit": "Dunum" } }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Equal(AreaUnit.Dunum, cmd.TotalArea!.Value.Unit);
    }

    [Fact]
    public void Rejects_negative_totalRooms()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "totalRooms": -1 }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_negative_bedroomCount()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "bedroomCount": -1 }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Accepts_zero_bedroomCount()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "bedroomCount": 0 }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Equal(0, cmd.BedroomCount);
    }

    [Fact]
    public void Rejects_non_array_features()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "features": "Elevator" }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Accepts_empty_features_array()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "features": [] }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Empty(cmd.Features!);
    }

    [Fact]
    public void Rejects_invalid_feature_name()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "features": ["NonExistent"] }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_numeric_feature_in_array()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "features": [42] }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Valid_location_is_parsed()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus",
              "location": { "latitude": 33.513, "longitude": 36.292 } } }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.NotNull(cmd.Address.Location);
        Assert.Equal(33.513, cmd.Address.Location!.Value.Latitude);
        Assert.Equal(36.292, cmd.Address.Location.Value.Longitude);
    }

    [Fact]
    public void Rejects_location_with_out_of_range_latitude()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus",
              "location": { "latitude": 91, "longitude": 36 } } }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Rejects_location_missing_longitude()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus",
              "location": { "latitude": 33.5 } } }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Null_optional_string_is_accepted()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus", "street": null } }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Null(cmd.Address.Street);
    }

    [Fact]
    public void Rejects_construction_year_zero()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "House", "address": { "city": "Damascus" }, "constructionYear": 0 }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }

    [Fact]
    public void Category_parsing_is_case_insensitive()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "apartment", "address": { "city": "Damascus" } }
            """);
        bool parsed = MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out var cmd);
        Assert.True(parsed);
        Assert.Equal(PropertyCategory.Apartment, cmd.Category);
    }

    [Fact]
    public void Rejects_undefined_category_numeric_string()
    {
        using var doc = JsonDocument.Parse("""
            { "category": "99", "address": { "city": "Damascus" } }
            """);
        Assert.False(MarketPropertyCreateRequestParser.TryParse(doc.RootElement, out _));
    }
}
