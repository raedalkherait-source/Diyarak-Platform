using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlMarketListingRepository
    : IMarketListingRepository
{
    private const string UniqueViolationSqlState = "23505";

    private readonly PlatformDbContext _context;

    public PostgreSqlMarketListingRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<MarketListing?> FindByIdAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        MarketListingRecord? record =
            await _context.MarketListings
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    listing => listing.Id == listingId,
                    cancellationToken);

        return record is null
            ? null
            : MarketListingRecordMapper.ToDomain(record);
    }

    public async Task<IReadOnlyDictionary<Guid, MarketListing>> FindByIdsAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listingIds);

        if (listingIds.Count == 0)
            return new Dictionary<Guid, MarketListing>();

        Guid[] ids = [.. listingIds.Distinct()];
        List<MarketListingRecord> records =
            await _context.MarketListings
                .AsNoTracking()
                .Where(listing => ids.Contains(listing.Id))
                .ToListAsync(cancellationToken);

        return records.ToDictionary(
            record => record.Id,
            MarketListingRecordMapper.ToDomain);
    }

    public async Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(
        Guid publisherUserId,
        CancellationToken cancellationToken = default)
    {
        List<MarketListingRecord> records =
            await _context.MarketListings
                .AsNoTracking()
                .Where(
                    listing =>
                        listing.PublisherUserId == publisherUserId)
                .ToListAsync(cancellationToken);

        return records
            .Select(MarketListingRecordMapper.ToDomain)
            .ToArray();
    }

    public async Task<OwnedListingSlice> FindPageByPublisherUserIdAsync(
        Guid publisherUserId,
        OwnedListingFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // Only small columns of all of the owner's listings, so that the words are compared by the
        // rules of PlaceName and the statuses are counted in the same pass.
        var owned = await _context.MarketListings
            .AsNoTracking()
            .Where(listing => listing.PublisherUserId == publisherUserId)
            .Select(listing => new
            {
                listing.Id,
                Status = (ListingStatus)listing.Status,
                listing.CreatedAt,
                listing.SubjectId,
                listing.Headline,
                // Asked to confirm, or paused because nobody did (ADR-0110).
                Awaiting =
                    (listing.Status == (int)ListingStatus.Published && listing.ConfirmationRequestedAt != null) ||
                    (listing.Status == (int)ListingStatus.Paused && listing.ExpiredAt != null),
            })
            .ToListAsync(cancellationToken);

        Dictionary<Guid, string[]> placeWords = filter.HasText
            ? await _context.MarketProperties
                .AsNoTracking()
                .Where(property => _context.MarketListings.Any(
                    listing => listing.PublisherUserId == publisherUserId && listing.SubjectId == property.Id))
                .Select(property => new { property.Id, property.PlaceWords })
                .ToDictionaryAsync(property => property.Id, property => property.PlaceWords, cancellationToken)
            : [];

        var found = owned
            .Where(listing => filter.MatchesText(listing.Headline, placeWords.GetValueOrDefault(listing.SubjectId)))
            .ToArray();

        Guid[] matching =
        [
            .. found
                .Where(listing => filter.MatchesStatus(listing.Status) && (listing.Awaiting || !filter.AwaitingConfirmation))
                .OrderByDescending(listing => listing.CreatedAt ?? DateTimeOffset.MinValue)
                .ThenBy(listing => listing.Id)
                .Select(listing => listing.Id),
        ];

        Guid[] page = [.. matching.Skip(skip).Take(take)];
        IReadOnlyDictionary<Guid, MarketListing> listings = page.Length > 0
            ? await FindByIdsAsync(page, cancellationToken)
            : new Dictionary<Guid, MarketListing>();

        return new OwnedListingSlice(
            [.. page.Where(listings.ContainsKey).Select(id => listings[id])],
            matching.Length,
            owned.CountBy(listing => listing.Status).ToDictionary(),
            found.CountBy(listing => listing.Status).ToDictionary(),
            found.Count(listing => listing.Awaiting));
    }

    public async Task AddAsync(
        MarketListing listing,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        MarketListingRecord record =
            MarketListingRecordMapper.FromDomain(listing);

        _context.MarketListings.Add(record);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryAddAsync(
        MarketListing listing,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        MarketListingRecord record =
            MarketListingRecordMapper.FromDomain(listing);

        _context.MarketListings.Add(record);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is Npgsql.PostgresException { SqlState: UniqueViolationSqlState })
        {
            _context.Entry(record).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> TrySaveAsync(
        MarketListing listing,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedVersion);

        MarketListingRecord record =
            MarketListingRecordMapper.FromDomain(listing);

        record.Version = checked(expectedVersion + 1);

        var entry = _context.MarketListings.Attach(record);
        entry.State = EntityState.Modified;
        entry.Property(candidate => candidate.Version).OriginalValue =
            expectedVersion;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }
}
