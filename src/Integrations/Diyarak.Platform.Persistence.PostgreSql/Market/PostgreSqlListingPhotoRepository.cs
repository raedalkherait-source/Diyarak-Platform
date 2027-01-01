using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal static class PostgreSqlPhotoRepository
{
    /// <summary>Positions a reorder may use for a moment: the saved range, then as many again to park photos in.</summary>
    internal const int PositionLimitDuringReorder = 2 * ListingPhoto.MaximumPhotosPerListing;
}

internal sealed class PostgreSqlListingPhotoRepository(PlatformDbContext context)
    : PostgreSqlPhotoRepository<MarketListingPhotoRecord>(context);

/// <summary>The photos of projects, in a table of their own (ADR-0209).</summary>
internal sealed class PostgreSqlProjectPhotoRepository(PlatformDbContext context)
    : PostgreSqlPhotoRepository<MarketProjectPhotoRecord>(context), IProjectPhotoRepository;

/// <summary>The photos of contractors' work, in a table of their own (ADR-0215).</summary>
internal sealed class PostgreSqlContractorPhotoRepository(PlatformDbContext context)
    : PostgreSqlPhotoRepository<MarketContractorPhotoRecord>(context), IContractorPhotoRepository;

internal abstract class PostgreSqlPhotoRepository<TRecord>
    : IListingPhotoRepository
    where TRecord : MarketPhotoRecord, new()
{
    private const string UniqueViolationSqlState = "23505";

    private readonly PlatformDbContext _context;

    protected PostgreSqlPhotoRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        List<TRecord> records =
            await _context.Set<TRecord>()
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

        List<TRecord> records =
            await _context.Set<TRecord>()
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
        TRecord? record =
            await _context.Set<TRecord>()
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

        var record = new TRecord
        {
            Id = photo.Id,
            ListingId = photo.ListingId,
            StorageKey = photo.StorageKey,
            Format = (int)photo.Format,
            SizeBytes = photo.SizeBytes,
            Position = photo.Position,
            UploadedAt = photo.UploadedAt,
            Fingerprint = photo.Fingerprint,
        };

        MarketPhotoFileDeletionRecord? queued = await _context.MarketPhotoFileDeletions
            .SingleOrDefaultAsync(deletion => deletion.StorageKey == photo.StorageKey, cancellationToken);

        _context.Set<TRecord>().Add(record);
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

        TRecord? record =
            await _context.Set<TRecord>()
                .SingleOrDefaultAsync(
                    candidate => candidate.Id == photo.Id && candidate.ListingId == photo.ListingId,
                    cancellationToken);

        if (record is null)
            return;

        _context.Set<TRecord>().Remove(record);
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

        List<TRecord> records =
            await _context.Set<TRecord>()
                .Where(photo => photo.ListingId == listingId)
                .ToListAsync(cancellationToken);

        if (records.Count != photoIds.Count || !records.Select(record => record.Id).ToHashSet().SetEquals(photoIds))
        {
            Detach(records);
            return false;
        }

        Dictionary<Guid, TRecord> byId = records.ToDictionary(record => record.Id);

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

    private void Detach(IEnumerable<TRecord> records)
    {
        foreach (TRecord record in records)
            _context.Entry(record).State = EntityState.Detached;
    }

    private static ListingPhoto ToDomain(TRecord record) =>
        new(
            record.Id,
            record.ListingId,
            record.StorageKey,
            (ListingPhotoFormat)record.Format,
            record.SizeBytes,
            record.Position,
            record.UploadedAt,
            record.Fingerprint);
}
