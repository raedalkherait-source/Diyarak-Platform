using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>The optional facts about the property in a row, as text (ADR-0137).</summary>
public sealed record BulkImportDetails(
    string? LivingArea = null,
    string? TotalRooms = null,
    string? BedroomCount = null,
    string? BathroomCount = null,
    string? FloorNumber = null,
    string? BuildingFloorCount = null,
    string? FinishingLevel = null,
    string? LegalTitleType = null,
    string? CommercialSubtype = null,
    string? ConstructionYear = null,
    string? ParkingSpaceCount = null,
    string? Features = null)
{
    // The limits of the portal's listing form.
    private const int MaximumSquareMeters = 100_000;
    private const int MaximumDunums = 10_000;
    private const string Dunum = "دونم";
    private const int MaximumCount = 100;
    private const int MaximumParkingSpaces = 1000;
    private const int EarliestConstructionYear = 1000;
    private const int YearsAhead = 10;

    /// <summary>What people write between features. A slash is part of names such as شرفة / تراس.</summary>
    private static readonly char[] FeatureSeparators = ['،', ',', '؛', ';', '\n', '\r'];

    /// <summary>Makes the property with these facts, or reports each that is wrong.</summary>
    /// <param name="category">The category, or null when the row has none that is valid.</param>
    /// <param name="thisYear">Flats are sold years before they are built, but not many years.</param>
    /// <param name="report">Takes the column and the text of a mistake.</param>
    internal Func<PropertyAddress, Guid, MarketProperty> Read(PropertyCategory? category, int thisYear, Action<string, string?> report)
    {
        Area? area = Valid("livingArea", LivingArea, ReadArea(LivingArea));
        int? rooms = Count("totalRooms", TotalRooms, 0, MaximumCount);
        int? bedrooms = Count("bedroomCount", BedroomCount, 0, MaximumCount);
        int? bathrooms = Count("bathroomCount", BathroomCount, 0, MaximumCount);
        int? floor = Valid("floorNumber", FloorNumber, ImportWords.Floor(FloorNumber));
        int? floors = Count("buildingFloorCount", BuildingFloorCount, 1, MarketProperty.MaximumFloorNumber);
        FinishingLevel? finishing = Valid("finishingLevel", FinishingLevel, ImportWords.Finishing(FinishingLevel));
        LegalTitleType? title = Valid("legalTitleType", LegalTitleType, ImportWords.LegalTitle(LegalTitleType));
        CommercialPropertySubtype? subtype = Valid("commercialSubtype", CommercialSubtype, ImportWords.CommercialSubtype(CommercialSubtype));

        int? year = Count("constructionYear", ConstructionYear, EarliestConstructionYear, thisYear + YearsAhead);
        int? parkingSpaces = Count("parkingSpaceCount", ParkingSpaceCount, 0, MaximumParkingSpaces);
        PropertyFeature[] features =
        [
            .. (Features ?? "")
                .Split(FeatureSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(word => Valid("features", word, ImportWords.Feature(word)))
                .OfType<PropertyFeature>()
                .Distinct(),
        ];

        if (floor > floors)
            report("floorNumber", FloorNumber);
        if (subtype is not null && category is not null and not PropertyCategory.CommercialProperty)
            report("commercialSubtype", CommercialSubtype);

        return (address, ownerUserId) => new MarketProperty(
            Guid.NewGuid(),
            category!.Value,
            address,
            livingArea: area,
            totalRooms: rooms,
            bedroomCount: bedrooms,
            bathroomCount: bathrooms,
            features: features,
            constructionYear: year,
            commercialSubtype: subtype,
            parkingSpaceCount: parkingSpaces,
            ownerUserId: ownerUserId,
            legalTitleType: title,
            finishingLevel: finishing,
            floorNumber: floor,
            buildingFloorCount: floors);

        T? Valid<T>(string column, string? text, T? value)
            where T : struct
        {
            if (value is null && !string.IsNullOrWhiteSpace(text))
                report(column, text);
            return value;
        }

        int? Count(string column, string? text, int minimum, int maximum) =>
            (int?)Valid(column, text, Number(text, minimum, maximum, decimals: 0));
    }

    /// <summary>Square metres, or dunums when the cell says so, as in "2.5 دونم" (ADR-0228).</summary>
    private static Area? ReadArea(string? text)
    {
        string typed = text?.Trim() ?? "";

        return typed.EndsWith(Dunum, StringComparison.Ordinal)
            ? Number(typed[..^Dunum.Length], 0.01m, MaximumDunums, decimals: 2) is { } dunums ? new Area(dunums, AreaUnit.Dunum) : null
            : Number(typed, 1, MaximumSquareMeters, decimals: 2) is { } squareMeters ? new Area(squareMeters, AreaUnit.SquareMeter) : null;
    }

    private static decimal? Number(string? text, decimal minimum, decimal maximum, int decimals) =>
        TypedNumber.Read(text) is { } number && number >= minimum && number <= maximum && decimal.Round(number, decimals) == number
            ? number
            : null;
}
