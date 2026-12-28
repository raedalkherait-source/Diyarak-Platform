using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Favorites;

/// <summary>Stores which Listings a user has saved.</summary>
public interface IListingFavoriteStore
{
    /// <summary>Saves the Listing with its price at this time, to tell the user when it changes (ADR-0226).</summary>
    /// <returns><c>false</c> when the Listing was already saved.</returns>
    public Task<bool> AddAsync(
        Guid userId,
        Guid listingId,
        ListingPrice? price,
        DateTimeOffset savedAt,
        CancellationToken cancellationToken = default);

    public Task RemoveAsync(
        Guid userId,
        Guid listingId,
        CancellationToken cancellationToken = default);

    /// <summary>How many of the user's saved Listings are published, which are the ones they see.</summary>
    public Task<int> CountPublishedAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    public Task<bool> ContainsAsync(
        Guid userId,
        Guid listingId,
        CancellationToken cancellationToken = default);

    /// <summary>How many users saved the Listing (shown only to its publisher).</summary>
    public Task<int> CountForListingAsync(
        Guid listingId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saved Listings that are currently published, most recently saved first. Saved Listings that
    /// are paused, closed or suspended are skipped but kept, so they return if republished.
    /// </summary>
    public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(
        Guid userId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saved Listings that were sold or rented after <paramref name="closedAfter"/>, most recently
    /// saved first.
    /// </summary>
    public Task<IReadOnlyList<EndedFavorite>> ListEndedAsync(
        Guid userId,
        DateTimeOffset closedAfter,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>Saved published Listings that ask another price than when they were saved, most recently saved first.</summary>
    public Task<IReadOnlyList<FavoritePriceChange>> ListPriceChangesAsync(
        Guid userId,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>A saved Listing whose price is another one now (ADR-0258).</summary>
public sealed record FavoritePriceChange(Guid ListingId, string Headline, ListingPrice SavedPrice, ListingPrice Price);

/// <summary>What the bell on the account page tells about saved Listings (ADR-0258).</summary>
public sealed record FavoriteNews(IReadOnlyList<FavoritePriceChange> PriceChanges, IReadOnlyList<EndedFavorite> Ended);

/// <summary>A saved Listing that was sold or rented. Its title is what the user knows it by.</summary>
public sealed record EndedFavorite(
    Guid ListingId,
    string Headline,
    ListingClosureReason Reason,
    DateTimeOffset SavedAt);

public static class ListingFavoriteErrors
{
    /// <summary>
    /// Counts published Listings only (ADR-0113). Users see no others, so they could not remove them to
    /// make room.
    /// </summary>
    public const int MaximumFavorites = 200;

    public static Error InvalidRequest { get; } =
        Error.Validation(
            "market.favorite.invalid_request",
            "The Listing identifier, actor and pagination must be valid.");

    public static Error NotFound { get; } =
        Error.NotFound(
            "market.favorite.listing_not_found",
            "The Listing does not exist or is not published.");

    public static Error LimitReached { get; } =
        Error.Conflict(
            "market.favorite.limit_reached",
            $"A user can save at most {MaximumFavorites} published Listings.");
}

public sealed record FavoriteListingPage(
    IReadOnlyList<PublishedListingProjection> Items,
    int Page,
    int PageSize,
    bool HasMore);

/// <summary>Saves a published Listing for the actor. Saving twice is not an error.</summary>
public sealed class AddListingFavoriteUseCase(
    IMarketListingRepository listings,
    IListingFavoriteStore favorites,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure(ListingFavoriteErrors.InvalidRequest);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);
        if (listing is null || !listing.IsPubliclyVisible)
            return Result.Failure(ListingFavoriteErrors.NotFound);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (await favorites.ContainsAsync(actorUserId, listingId, token))
                    return Result.Success();

                if (await favorites.CountPublishedAsync(actorUserId, token) >= ListingFavoriteErrors.MaximumFavorites)
                    return Result.Failure(ListingFavoriteErrors.LimitReached);

                await favorites.AddAsync(actorUserId, listingId, listing.Price, timeProvider.GetUtcNow(), token);
                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>Removes a saved Listing. Removing one that is not saved is not an error.</summary>
public sealed class RemoveListingFavoriteUseCase(IListingFavoriteStore favorites)
{
    public async Task<Result> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure(ListingFavoriteErrors.InvalidRequest);

        await favorites.RemoveAsync(actorUserId, listingId, cancellationToken);
        return Result.Success();
    }
}

public sealed class GetListingFavoriteStatusUseCase(IListingFavoriteStore favorites)
{
    public async Task<Result<bool>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure<bool>(ListingFavoriteErrors.InvalidRequest);

        return Result.Success(await favorites.ContainsAsync(actorUserId, listingId, cancellationToken));
    }
}

public sealed class ListListingFavoritesUseCase(
    IListingFavoriteStore favorites,
    IListingPhotoRepository photos)
{
    public const int MaximumPageSize = 100;

    public async Task<Result<FavoriteListingPage>> ExecuteAsync(
        Guid actorUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty ||
            page < 1 ||
            pageSize is < 1 or > MaximumPageSize ||
            (long)(page - 1) * pageSize >= ListingFavoriteErrors.MaximumFavorites)
        {
            return Result.Failure<FavoriteListingPage>(ListingFavoriteErrors.InvalidRequest);
        }

        IReadOnlyList<PublishedListingProjection> candidates = await favorites.ListPublishedAsync(
            actorUserId,
            (page - 1) * pageSize,
            pageSize + 1,
            cancellationToken);

        PublishedListingProjection[] items = [.. candidates.Take(pageSize)];

        if (items.Length > 0)
        {
            IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>> listingPhotos =
                await photos.ListByListingsAsync([.. items.Select(item => item.Listing.Id)], cancellationToken);

            items = [.. items.Select(item => listingPhotos.TryGetValue(item.Listing.Id, out IReadOnlyList<ListingPhoto>? found)
                ? item with { Photos = found }
                : item)];
        }

        // More than the maximum can be published at once, when paused ones return. Pages end there.
        bool hasMore = candidates.Count > pageSize && (long)page * pageSize < ListingFavoriteErrors.MaximumFavorites;

        return Result.Success(new FavoriteListingPage(items, page, pageSize, hasMore));
    }
}

/// <summary>
/// Saved Listings that were sold or rented in the last 90 days, so that they do not just disappear
/// (ADR-0113). Withdrawn and hidden ones are left out: visitors are told nothing about those.
/// </summary>
public sealed class ListEndedFavoritesUseCase(
    IListingFavoriteStore favorites,
    TimeProvider timeProvider)
{
    public async Task<Result<IReadOnlyList<EndedFavorite>>> ExecuteAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure<IReadOnlyList<EndedFavorite>>(ListingFavoriteErrors.InvalidRequest);

        return Result.Success(await favorites.ListEndedAsync(
            actorUserId,
            timeProvider.GetUtcNow() - MarketListing.PublicClosurePeriod,
            ListingFavoriteErrors.MaximumFavorites,
            cancellationToken));
    }
}

/// <summary>Changed prices, and what was sold or rented in the last 30 days, at most ten of each (ADR-0258).</summary>
public sealed class ListFavoriteNewsUseCase(
    IListingFavoriteStore favorites,
    TimeProvider timeProvider)
{
    public const int Days = 30;
    public const int MaximumOfEach = 10;

    public async Task<FavoriteNews> ExecuteAsync(Guid actorUserId, CancellationToken cancellationToken = default) =>
        new(
            await favorites.ListPriceChangesAsync(actorUserId, MaximumOfEach, cancellationToken),
            await favorites.ListEndedAsync(actorUserId, timeProvider.GetUtcNow().AddDays(-Days), MaximumOfEach, cancellationToken));
}
