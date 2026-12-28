using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlImportedListingQuery : IImportedListingQuery
{
    private readonly PlatformDbContext _context;

    public PostgreSqlImportedListingQuery(PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyList<ImportedListing>> HoldAndListOpenAsync(
        Guid publisherUserId,
        IReadOnlyCollection<string> headlines,
        CancellationToken cancellationToken = default)
    {
        await AdvisoryLock.HoldPublisherAsync(_context, publisherUserId, cancellationToken);
        return await ListOpenAsync(publisherUserId, headlines, cancellationToken);
    }

    internal async Task<IReadOnlyList<ImportedListing>> ListOpenAsync(
        Guid publisherUserId,
        IReadOnlyCollection<string> headlines,
        CancellationToken cancellationToken = default)
    {
        string[] wanted = [.. headlines];

        return await _context.MarketListings.AsNoTracking()
            .Where(listing =>
                listing.PublisherUserId == publisherUserId &&
                listing.Status != (int)ListingStatus.Closed &&
                listing.SubjectType == MarketListingSubjectTypes.Property &&
                listing.PublishingRole != null &&
                listing.TransactionIntent != null &&
                listing.Headline != null &&
                wanted.Contains(listing.Headline))
            .Join(
                _context.MarketProperties.AsNoTracking(),
                listing => listing.SubjectId,
                property => property.Id,
                (listing, property) => new ImportedListing(
                    listing.Headline!,
                    (PublishingRole)listing.PublishingRole!.Value,
                    (TransactionIntent)listing.TransactionIntent!.Value,
                    listing.PriceAmount,
                    listing.PriceCurrency,
                    (PropertyCategory)property.Category,
                    (SyrianGovernorate?)property.Governorate,
                    property.City,
                    property.District,
                    (RentPeriod?)listing.PricePeriod))
            .ToListAsync(cancellationToken);
    }
}
