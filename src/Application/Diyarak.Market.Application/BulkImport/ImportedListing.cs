using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>What tells one row of an import file from another. Two listings that agree in all of it are the same (ADR-0132).</summary>
public sealed record ImportedListing(
    string Headline,
    PublishingRole Role,
    TransactionIntent Intent,
    decimal? Price,
    string? Currency,
    PropertyCategory Category,
    SyrianGovernorate? Governorate,
    string City,
    string? District,
    RentPeriod? RentPeriod)
{
    internal static ImportedListing Of(MarketListing listing, MarketProperty property) =>
        new(
            listing.Headline!.Value,
            listing.Context!.PublishingRole,
            listing.Context.TransactionIntent,
            listing.Price!.Amount?.Amount,
            listing.Price.Amount?.Currency.Code,
            property.Category,
            property.Address.Governorate,
            property.Address.City,
            property.Address.District,
            listing.Price.RentPeriod);
}

public interface IImportedListingQuery
{
    /// <summary>
    /// The publisher's listings under these headlines that are not closed, once for each listing. The
    /// publisher's other imports wait until this transaction ends (ADR-0133).
    /// </summary>
    public Task<IReadOnlyList<ImportedListing>> HoldAndListOpenAsync(
        Guid publisherUserId,
        IReadOnlyCollection<string> headlines,
        CancellationToken cancellationToken = default);
}
