using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlListingPhotoRepository
    : IListingPhotoRepository
{
    /// <summary>Positions a reorder may use for a moment: the saved range, then as many again to park photos in.</summary>
    internal const int PositionLimitDuringReorder = 2 * ListingPhoto.MaximumPhotosPerListing;

    private const string UniqueViolationSqlState = "23505";

    private readonly PlatformDbContext _context;

    public PostgreSqlListingPhotoRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        List<MarketListingPhotoRecord> records =
            await _context.MarketListingPhotos
                .AsNoTracking()
                .Where(photo => photo.ListingId == listingId)
                .OrderBy(photo => photo.Position)
                .ToListAsync(cancellationToken);

        return [.. records.Select(ToDomain)];
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listingIds);

        if (listingIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<ListingPhoto>>();

        Guid[] ids = [.. listingIds.Distinct()];

        List<MarketListingPhotoRecord> records =
            await _context.MarketListingPhotos
                .AsNoTracking()
                .Where(photo => ids.Contains(photo.ListingId))
                .OrderBy(photo => photo.ListingId)
                .ThenBy(photo => photo.Position)
                .ToListAsync(cancellationToken);

        return records
            .GroupBy(record => record.ListingId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<ListingPhoto>)[.. group.Select(ToDomain)]);
    }

    public async Task<ListingPhoto?> FindAsync(
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken = default)
    {
        MarketListingPhotoRecord? record =
            await _context.MarketListingPhotos
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    photo => photo.Id == photoId && photo.ListingId == listingId,
                    cancellationToken);

        return record is null ? null : ToDomain(record);
    }

    public async Task<bool> TryAddAsync(
        ListingPhoto photo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photo);

        var record = new MarketListingPhotoRecord
        {
            Id = photo.Id,
            ListingId = photo.ListingId,
            StorageKey = photo.StorageKey,
            Format = (int)photo.Format,
            SizeBytes = photo.SizeBytes,
            Position = photo.Position,
            UploadedAt = photo.UploadedAt,
        };

        MarketPhotoFileDeletionRecord? queued = await _context.MarketPhotoFileDeletions
            .SingleOrDefaultAsync(deletion => deletion.StorageKey == photo.StorageKey, cancellationToken);

        _context.MarketListingPhotos.Add(record);
        if (queued is not null)
            _context.MarketPhotoFileDeletions.Remove(queued);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // The file was deleted from the queue meanwhile: the upload took far too long.
            Forget();
            return false;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is Npgsql.PostgresException { SqlState: UniqueViolationSqlState })
        {
            Forget();
            return false;
        }

        void Forget()
        {
            _context.Entry(record).State = EntityState.Detached;
            if (queued is not null)
                _context.Entry(queued).State = EntityState.Detached;
        }
    }

    public async Task DeleteAsync(
        ListingPhoto photo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photo);

        MarketListingPhotoRecord? record =
            await _context.MarketListingPhotos
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == photo.Id && candidate.ListingId == photo.ListingId,
                    cancellationToken);

        if (record is null)
            return;

        _context.MarketListingPhotos.Remove(record);
        List<MarketPhotoFileDeletionRecord> queued = _context.QueuePhotoFileDeletions([record.StorageKey]);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            // Another request deleted the photo at the same moment, such as a double press (ADR-0161).
            Detach([record]);
            foreach (MarketPhotoFileDeletionRecord deletion in queued)
                _context.Entry(deletion).State = EntityState.Detached;
        }
    }

    public async Task<bool> TryReorderAsync(
        Guid listingId,
        IReadOnlyList<Guid> photoIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photoIds);

        List<MarketListingPhotoRecord> records =
            await _context.MarketListingPhotos
                .Where(photo => photo.ListingId == listingId)
                .ToListAsync(cancellationToken);

        if (records.Count != photoIds.Count || !records.Select(record => record.Id).ToHashSet().SetEquals(photoIds))
        {
            Detach(records);
            return false;
        }

        Dictionary<Guid, MarketListingPhotoRecord> byId = records.ToDictionary(record => record.Id);

        if (photoIds.Select((id, index) => byId[id].Position == index).All(inPlace => inPlace))
            return true;

        try
        {
            // Two steps, so that no photo ever takes a position another one still holds.
            for (int index = 0; index < photoIds.Count; index++)
                byId[photoIds[index]].Position = ListingPhoto.MaximumPhotosPerListing + index;

            await _context.SaveChangesAsync(cancellationToken);

            for (int index = 0; index < photoIds.Count; index++)
                byId[photoIds[index]].Position = index;

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A photo was deleted meanwhile.
            Detach(records);
            return false;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is Npgsql.PostgresException { SqlState: UniqueViolationSqlState })
        {
            Detach(records);
            return false;
        }
    }

    private void Detach(IEnumerable<MarketListingPhotoRecord> records)
    {
        foreach (MarketListingPhotoRecord record in records)
            _context.Entry(record).State = EntityState.Detached;
    }

    private static ListingPhoto ToDomain(MarketListingPhotoRecord record) =>
        new(
            record.Id,
            record.ListingId,
            record.StorageKey,
            (ListingPhotoFormat)record.Format,
            record.SizeBytes,
            record.Position,
            record.UploadedAt);
}
