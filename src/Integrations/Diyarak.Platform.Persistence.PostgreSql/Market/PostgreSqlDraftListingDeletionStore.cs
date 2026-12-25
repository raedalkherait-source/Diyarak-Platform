using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlDraftListingDeletionStore
    : IDraftListingDeletionStore
{
    private readonly PlatformDbContext _context;

    public PostgreSqlDraftListingDeletionStore(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<bool> TryDeleteListingAsync(
        Guid listingId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        int deleted = await _context.MarketListings
            .Where(listing =>
                listing.Id == listingId &&
                listing.Version == expectedVersion &&
                listing.Status == (int)ListingStatus.Draft)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted == 1;
    }

    public async Task<IReadOnlyList<string>> DeletePhotosAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        List<string> storageKeys = await _context.MarketListingPhotos
            .Where(photo => photo.ListingId == listingId)
            .Select(photo => photo.StorageKey)
            .ToListAsync(cancellationToken);

        await _context.MarketListingPhotos
            .Where(photo => photo.ListingId == listingId)
            .ExecuteDeleteAsync(cancellationToken);

        // Forgotten once saved, so that a retried transaction inserts them again.
        List<MarketPhotoFileDeletionRecord> queued = _context.QueuePhotoFileDeletions(storageKeys);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            foreach (MarketPhotoFileDeletionRecord record in queued)
                _context.Entry(record).State = EntityState.Detached;
        }

        return storageKeys;
    }

    public async Task DeletePropertyIfUnreferencedAsync(
        Guid propertyId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        await _context.MarketProperties
            .Where(property =>
                property.Id == propertyId &&
                property.OwnerUserId == ownerUserId &&
                !_context.MarketListings.Any(listing =>
                    listing.SubjectId == propertyId &&
                    listing.SubjectType == MarketListingSubjectTypes.Property))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
