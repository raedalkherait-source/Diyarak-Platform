using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlListingFavoriteStore
    : IListingFavoriteStore
{
    private const string UniqueViolationSqlState = "23505";

    private readonly PlatformDbContext _context;

    public PostgreSqlListingFavoriteStore(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<bool> AddAsync(
        Guid userId,
        Guid listingId,
        ListingPrice? price,
        DateTimeOffset savedAt,
        CancellationToken cancellationToken = default)
    {
        var record = new MarketListingFavoriteRecord
        {
            UserId = userId,
            ListingId = listingId,
            CreatedAt = savedAt,
            SavedPriceAmount = price?.Amount?.Amount,
            SavedPriceCurrency = price?.Amount?.Currency.Code,
            SavedPricePeriod = (int?)price?.RentPeriod,
        };

        _context.MarketListingFavorites.Add(record);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: UniqueViolationSqlState })
        {
            // A parallel request saved the same Listing first.
            return false;
        }
        finally
        {
            _context.Entry(record).State = EntityState.Detached;
        }
    }

    public Task RemoveAsync(
        Guid userId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        return _context.MarketListingFavorites
            .Where(favorite => favorite.UserId == userId && favorite.ListingId == listingId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task<int> CountPublishedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _context.MarketListingFavorites
            .Where(favorite => favorite.UserId == userId)
            .Join(
                _context.MarketListings.Where(listing =>
                    listing.Status == (int)ListingStatus.Published &&
                    listing.SubjectType == MarketListingSubjectTypes.Property),
                favorite => favorite.ListingId,
                listing => listing.Id,
                (favorite, listing) => listing.Id)
            .CountAsync(cancellationToken);
    }

    public Task<bool> ContainsAsync(
        Guid userId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        return _context.MarketListingFavorites
            .AnyAsync(favorite => favorite.UserId == userId && favorite.ListingId == listingId, cancellationToken);
    }

    public Task<int> CountForListingAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        return _context.MarketListingFavorites
            .CountAsync(favorite => favorite.ListingId == listingId, cancellationToken);
    }

    public async Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(
        Guid userId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        var records = await _context.MarketListingFavorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId)
            .Join(
                _context.MarketListings.AsNoTracking().Where(listing =>
                    listing.Status == (int)ListingStatus.Published &&
                    listing.SubjectType == MarketListingSubjectTypes.Property),
                favorite => favorite.ListingId,
                listing => listing.Id,
                (favorite, listing) => new { Favorite = favorite, Listing = listing })
            .Join(
                _context.MarketProperties.AsNoTracking(),
                pair => pair.Listing.SubjectId,
                property => property.Id,
                (pair, property) => new { pair.Favorite, pair.Listing, Property = property })
            .OrderByDescending(row => row.Favorite.CreatedAt)
            .ThenBy(row => row.Listing.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return [.. records.Select(row => new PublishedListingProjection(
            MarketListingRecordMapper.ToDomain(row.Listing),
            MarketPropertyRecordMapper.ToDomain(row.Property))
        {
            SavedPrice = SavedPrice(row.Favorite),
        })];
    }

    public async Task<IReadOnlyList<FavoritePriceChange>> ListPriceChangesAsync(
        Guid userId,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // The same rule as ListingPrice.AsksTheSameAs.
        var rows = await _context.MarketListingFavorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId && favorite.SavedPriceAmount != null)
            .Join(
                _context.MarketListings.AsNoTracking().Where(listing =>
                    listing.Status == (int)ListingStatus.Published &&
                    listing.SubjectType == MarketListingSubjectTypes.Property),
                favorite => favorite.ListingId,
                listing => listing.Id,
                (favorite, listing) => new { Favorite = favorite, listing.Id, listing.Headline, listing.PriceAmount, listing.PriceCurrency, listing.PricePeriod, listing.PriceIsNegotiable })
            .Where(row =>
                row.PriceAmount != row.Favorite.SavedPriceAmount ||
                row.PriceCurrency != row.Favorite.SavedPriceCurrency ||
                row.PricePeriod != row.Favorite.SavedPricePeriod)
            .OrderByDescending(row => row.Favorite.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new FavoritePriceChange(
            row.Id,
            row.Headline!,
            SavedPrice(row.Favorite)!,
            row is { PriceAmount: { } amount, PriceCurrency: { } currency }
                ? ListingPrice.Known(new Money(amount, Currency.Create(currency)), (RentPeriod?)row.PricePeriod, row.PriceIsNegotiable)
                : ListingPrice.OnRequest()))];
    }

    private static ListingPrice? SavedPrice(MarketListingFavoriteRecord favorite) =>
        favorite is { SavedPriceAmount: { } amount, SavedPriceCurrency: { } currency }
            ? ListingPrice.Known(new Money(amount, Currency.Create(currency)), (RentPeriod?)favorite.SavedPricePeriod)
            : null;

    public async Task<IReadOnlyList<EndedFavorite>> ListEndedAsync(
        Guid userId,
        DateTimeOffset closedAfter,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // The same rule as Listing.IsClosurePublicAt.
        return await _context.MarketListingFavorites
            .AsNoTracking()
            .Where(favorite => favorite.UserId == userId)
            .Join(
                _context.MarketListings.AsNoTracking().Where(listing =>
                    listing.Status == (int)ListingStatus.Closed &&
                    (listing.ClosureReason == (int)ListingClosureReason.Sold ||
                        listing.ClosureReason == (int)ListingClosureReason.Rented) &&
                    listing.ClosedAt > closedAfter),
                favorite => favorite.ListingId,
                listing => listing.Id,
                (favorite, listing) => new { favorite.CreatedAt, listing.Id, listing.Headline, listing.ClosureReason })
            .OrderByDescending(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(take)
            .Select(row => new EndedFavorite(row.Id, row.Headline!, (ListingClosureReason)row.ClosureReason!.Value, row.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
