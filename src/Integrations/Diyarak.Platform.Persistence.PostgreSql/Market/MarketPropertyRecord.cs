namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketPropertyRecord
{
    public Guid Id { get; set; }

    public Guid? OwnerUserId { get; set; }

    public long Version { get; set; }

    public int Category { get; set; }

    public int? Governorate { get; set; }

    public string City { get; set; } = string.Empty;

    public string? District { get; set; }

    /// <summary>What a search for a place finds this property by (ADR-0126).</summary>
    public string[] PlaceWords { get; set; } = [];

    public string? Street { get; set; }

    public string? HouseNumber { get; set; }

    public string? PostalCode { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public decimal? LivingAreaValue { get; set; }

    public int? LivingAreaUnit { get; set; }

    public decimal? UsableAreaValue { get; set; }

    public int? UsableAreaUnit { get; set; }

    public decimal? TotalRooms { get; set; }

    public int? BedroomCount { get; set; }

    public int? BathroomCount { get; set; }

    public int? FurnishingQuality { get; set; }

    public int[] Features { get; set; } = [];

    public int? ConstructionYear { get; set; }

    public int? LastModernizationYear { get; set; }

    public int? CommercialSubtype { get; set; }

    public decimal? SalesAreaValue { get; set; }

    public int? SalesAreaUnit { get; set; }

    public decimal? TotalAreaValue { get; set; }

    public int? TotalAreaUnit { get; set; }

    public int? ParkingSpaceCount { get; set; }

    public int? LegalTitleType { get; set; }

    public int? FinishingLevel { get; set; }

    public int? FloorNumber { get; set; }

    public int? BuildingFloorCount { get; set; }
}
