using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application;

/// <summary>
/// What everyone may see of a sold or rented Listing: enough to say what it was and to find others
/// like it. It has no headline, price, photo, contact, publisher, city or map.
/// </summary>
public sealed record ListingClosureProjection(
    Guid ListingId,
    ListingClosureReason Reason,
    TransactionIntent TransactionIntent,
    PropertyCategory PropertyCategory,
    CommercialPropertySubtype? CommercialSubtype,
    SyrianGovernorate? Governorate);

/// <summary>
/// Tells visitors with a link to a Listing that it was sold or rented, for as long as that is public
/// (ADR-0113). Listings that are withdrawn, hidden or unknown are all simply not found.
/// </summary>
public sealed class GetListingClosureUseCase(
    IMarketListingRepository listings,
    IMarketPropertyRepository properties,
    TimeProvider timeProvider)
{
    public async Task<Result<ListingClosureProjection>> ExecuteAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty)
            return Result.Failure<ListingClosureProjection>(GetListingErrors.InvalidIdentifier);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);

        if (listing is not { ClosureReason: { } reason, Context: { } context } ||
            !listing.IsClosurePublicAt(timeProvider.GetUtcNow()) ||
            listing.SubjectReference.SubjectType != MarketListingSubjectTypes.Property)
        {
            return Result.Failure<ListingClosureProjection>(GetListingErrors.NotFound);
        }

        MarketProperty? property = await properties.FindByIdAsync(listing.SubjectReference.SubjectId, cancellationToken);

        return property is null
            ? Result.Failure<ListingClosureProjection>(GetListingErrors.NotFound)
            : Result.Success(new ListingClosureProjection(
                listing.Id,
                reason,
                context.TransactionIntent,
                property.Category,
                property.CommercialSubtype,
                property.Address.Governorate));
    }
}
