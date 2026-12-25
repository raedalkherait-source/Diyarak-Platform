using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

/// <summary>
/// Finds Published listings nobody confirmed for too long (ADR-0110). A paid promotion counts like a
/// confirmation until it ends: a featured listing is never paused, and the period starts again when
/// its featuring ends.
/// </summary>
public interface IStaleListingQuery
{
    /// <summary>
    /// Published listings neither confirmed nor featured since <paramref name="since"/> whose
    /// publisher was not asked to confirm them yet, or was asked before featuring them; longest
    /// unconfirmed first.
    /// </summary>
    public Task<IReadOnlyList<Guid>> ListDueForConfirmationRequestAsync(
        DateTimeOffset since,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Published listings neither confirmed nor featured since <paramref name="since"/> whose
    /// publisher was asked to confirm them before <paramref name="askedBefore"/>, and has not featured
    /// them since; longest unconfirmed first.
    /// </summary>
    public Task<IReadOnlyList<Guid>> ListDueForExpiryAsync(
        DateTimeOffset since,
        DateTimeOffset askedBefore,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the listing was featured at any time after <paramref name="since"/>, including a
    /// promotion paid to start later.
    /// </summary>
    public Task<bool> WasFeaturedSinceAsync(
        Guid listingId,
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    /// <summary>When the latest promotion of each listing ends, for the listings ever featured.</summary>
    public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> FindFeaturedUntilAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default);
}

/// <summary>The rules of the confirmation period (ADR-0110).</summary>
public static class ListingExpiryRules
{
    /// <summary>
    /// How long before the end of the period the publisher is asked to confirm the listing. A listing
    /// is never paused sooner than this after the request.
    /// </summary>
    public static TimeSpan ConfirmationNotice { get; } = TimeSpan.FromDays(7);

    /// <summary>
    /// When a Published listing is paused unless it is confirmed first. This is the period after its
    /// last confirmation, or after the end of its latest featuring if that is later. It is also never
    /// sooner than <see cref="ConfirmationNotice"/> after its publisher is asked. A request made
    /// before the latest featuring ended no longer counts, so a new one will be made.
    /// </summary>
    public static DateTimeOffset ConfirmBy(
        TimeSpan period,
        DateTimeOffset confirmedAt,
        DateTimeOffset? featuredUntil,
        DateTimeOffset? requestedAt,
        DateTimeOffset now)
    {
        DateTimeOffset deadline = (featuredUntil > confirmedAt ? featuredUntil.Value : confirmedAt) + period;
        DateTimeOffset asked = requestedAt is { } at && !(featuredUntil > at) ? at : now;
        DateTimeOffset earliest = asked + ConfirmationNotice;

        return deadline > earliest ? deadline : earliest;
    }
}

/// <summary>
/// How many publishers a run asked to confirm a listing, how many listings it paused, and how many
/// changed since they were found.
/// </summary>
public sealed record ListingExpiryRun(int Requested, int Expired, int Skipped);

/// <summary>
/// Keeps Published listings current (ADR-0110):
/// <list type="bullet">
/// <item>A week before a listing's period ends, its publisher is asked to confirm it is still
/// available.</item>
/// <item>A listing still unconfirmed when the period ends, and at least a week after the request, is
/// paused. The publisher can resume it.</item>
/// </list>
/// Each step records a notice for the publisher in the listing's own transaction, after checking the
/// listing again. A listing confirmed, featured, edited or paused since it was found is left as it is.
/// </summary>
public sealed class ExpireStaleListingsUseCase(
    IStaleListingQuery staleListings,
    IMarketListingRepository listings,
    IOwnerNoticeOutbox notices,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<ListingExpiryRun> ExecuteAsync(
        TimeSpan period,
        int maximumListings,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(period, ListingExpiryRules.ConfirmationNotice);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumListings, 1);

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset pauseConfirmedBefore = now - period;
        DateTimeOffset pauseAskedBefore = now - ListingExpiryRules.ConfirmationNotice;
        DateTimeOffset askConfirmedBefore = pauseConfirmedBefore + ListingExpiryRules.ConfirmationNotice;

        // Pausing first means a run never asks about a listing and pauses it too.
        IReadOnlyList<Guid> dueForExpiry =
            await staleListings.ListDueForExpiryAsync(pauseConfirmedBefore, pauseAskedBefore, maximumListings, cancellationToken);

        int expired = 0;
        foreach (Guid listingId in dueForExpiry)
        {
            bool changed = await TryChangeAsync(
                listingId,
                (listing, token) => IsDueForExpiryAsync(listing, pauseConfirmedBefore, pauseAskedBefore, token),
                listing => listing.Expire(now),
                OwnerNoticeKind.ListingExpired,
                now,
                cancellationToken);

            if (changed)
                expired++;
        }

        IReadOnlyList<Guid> dueForRequest =
            await staleListings.ListDueForConfirmationRequestAsync(askConfirmedBefore, maximumListings, cancellationToken);

        int requested = 0;
        foreach (Guid listingId in dueForRequest)
        {
            bool changed = await TryChangeAsync(
                listingId,
                (listing, token) => IsDueForConfirmationRequestAsync(listing, askConfirmedBefore, token),
                listing => listing.RequestConfirmation(now),
                OwnerNoticeKind.ListingConfirmationRequested,
                now,
                cancellationToken);

            if (changed)
                requested++;
        }

        return new ListingExpiryRun(requested, expired, dueForExpiry.Count + dueForRequest.Count - expired - requested);
    }

    /// <summary>
    /// Its publisher was asked long enough ago, and has not featured it since: a promotion bought
    /// after the request moves the end of the period, and calls for a new request.
    /// </summary>
    private async Task<bool> IsDueForExpiryAsync(
        MarketListing listing,
        DateTimeOffset confirmedBefore,
        DateTimeOffset askedBefore,
        CancellationToken cancellationToken) =>
        listing.ConfirmedAt < confirmedBefore &&
        listing.ConfirmationRequestedAt is { } requestedAt &&
        requestedAt < askedBefore &&
        !await staleListings.WasFeaturedSinceAsync(
            listing.Id,
            requestedAt < confirmedBefore ? requestedAt : confirmedBefore,
            cancellationToken);

    private async Task<bool> IsDueForConfirmationRequestAsync(
        MarketListing listing,
        DateTimeOffset confirmedBefore,
        CancellationToken cancellationToken) =>
        listing.ConfirmedAt < confirmedBefore &&
        !await staleListings.WasFeaturedSinceAsync(listing.Id, confirmedBefore, cancellationToken) &&
        (listing.ConfirmationRequestedAt is not { } requestedAt ||
            await staleListings.WasFeaturedSinceAsync(listing.Id, requestedAt, cancellationToken));

    private async Task<bool> TryChangeAsync(
        Guid listingId,
        Func<MarketListing, CancellationToken, Task<bool>> isDue,
        Action<MarketListing> change,
        OwnerNoticeKind notice,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Result result = await transactionRunner.ExecuteAsync(
            async token =>
            {
                MarketListing? listing = await listings.FindByIdAsync(listingId, token);
                if (listing is null ||
                    listing.Status != ListingStatus.Published ||
                    !await isDue(listing, token))
                {
                    return Result.Failure(ListingExpiryErrors.Changed);
                }

                long expectedVersion = listing.Version;
                change(listing);

                if (!await listings.TrySaveAsync(listing, expectedVersion, token))
                    return Result.Failure(ListingExpiryErrors.Changed);

                await notices.RecordAsync(listing.Id, notice, now, token);
                return Result.Success();
            },
            cancellationToken);

        return result.IsSuccess;
    }
}

public static class ListingExpiryErrors
{
    public static Error Changed { get; } =
        Error.Conflict(
            "market.listing_expiry.changed",
            "The Listing was confirmed, featured, changed or removed since it was found.");
}
