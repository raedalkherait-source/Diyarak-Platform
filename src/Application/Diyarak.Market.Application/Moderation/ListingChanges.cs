using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.Moderation;

/// <summary>What makes a listing another one than moderators approved (ADR-0204). The price is not part of it.</summary>
[Flags]
public enum ListingChange
{
    None = 0,
    Headline = 1,

    /// <summary>Sale instead of rent, or who offers it.</summary>
    Offer = 2,
    Photos = 4,

    /// <summary>The kind of property, its address, or its legal title.</summary>
    Property = 8,
    Description = 16,
}

/// <summary>What changed on a listing since moderators last looked at its changes.</summary>
/// <param name="ListingId">The listing.</param>
/// <param name="What">Everything that changed.</param>
/// <param name="PreviousHeadline">The headline before the first of these changes, when it is among them.</param>
/// <param name="FirstAt">Since when moderators have something to look at.</param>
/// <param name="LastAt">The latest change. Moderators say up to which one they have looked.</param>
public sealed record ListingChanges(Guid ListingId, ListingChange What, string? PreviousHeadline, DateTimeOffset FirstAt, DateTimeOffset LastAt);

public interface IListingChangeStore
{
    /// <summary>Adds to what is recorded already, and keeps its first time and first headline.</summary>
    public Task RecordAsync(Guid listingId, ListingChange what, string? previousHeadline, DateTimeOffset at, CancellationToken cancellationToken = default);

    /// <summary>The same for every published or paused listing of a property.</summary>
    public Task RecordPropertyAsync(Guid propertyId, DateTimeOffset at, CancellationToken cancellationToken = default);

    public Task<ListingChanges?> FindAsync(Guid listingId, CancellationToken cancellationToken = default);

    /// <summary>Changes of published listings, the longest waiting first.</summary>
    public Task<IReadOnlyList<ListingChanges>> ListPublishedAsync(int take, CancellationToken cancellationToken = default);

    /// <returns>Whether there was something to forget. With a time: only if nothing changed after it.</returns>
    public Task<bool> ForgetAsync(Guid listingId, DateTimeOffset? lastAt, CancellationToken cancellationToken = default);
}

/// <summary>
/// Notes for moderators what changes on listings that visitors saw already, unless review is off (ADR-0204).
/// With <c>copies</c>, photos that would have held back a draft are noted in every mode (ADR-0320).
/// </summary>
public sealed class ListingChangeRecorder(ReviewBeforePublicationMode mode, IListingChangeStore store, TimeProvider timeProvider, IPhotoCopyStore? copies = null)
{
    public Task RecordAsync(MarketListing listing, ListingChange what, string? previousHeadline, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        // Moderators see a draft, a waiting and a suspended listing before visitors do.
        return mode == ReviewBeforePublicationMode.Off || what == ListingChange.None || !WasPublic(listing)
            ? Task.CompletedTask
            : store.RecordAsync(listing.Id, what, previousHeadline, timeProvider.GetUtcNow(), cancellationToken);
    }

    /// <summary>After a photo was added. With review on, it is noted already.</summary>
    public async Task RecordCopiedPhotosAsync(MarketListing listing, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        if (mode == ReviewBeforePublicationMode.Off && copies is not null && WasPublic(listing) && await copies.HasPhotosToReviewAsync(listing.Id, cancellationToken))
            await store.RecordAsync(listing.Id, ListingChange.Photos, null, timeProvider.GetUtcNow(), cancellationToken);
    }

    public Task RecordPropertyAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
        mode == ReviewBeforePublicationMode.Off
            ? Task.CompletedTask
            : store.RecordPropertyAsync(propertyId, timeProvider.GetUtcNow(), cancellationToken);

    private static bool WasPublic(MarketListing listing) => listing.Status is ListingStatus.Published or ListingStatus.Paused;

    /// <summary>The parts of a property that make it another one.</summary>
    internal static object Identity(MarketProperty property) => (property.Category, property.Address, property.LegalTitleType);
}

public sealed record ChangedListing(MarketListing Listing, ListingChanges Changes);

public sealed class ListChangedListingsUseCase(IListingChangeStore store, IMarketListingRepository listings)
{
    public const int Maximum = 200;

    public async Task<IReadOnlyList<ChangedListing>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ListingChanges> changes = await store.ListPublishedAsync(Maximum, cancellationToken);
        IReadOnlyDictionary<Guid, MarketListing> found = await listings.FindByIdsAsync([.. changes.Select(change => change.ListingId)], cancellationToken);
        return [.. changes.Where(change => found.ContainsKey(change.ListingId)).Select(change => new ChangedListing(found[change.ListingId], change))];
    }
}

/// <summary>A moderator has looked at the changes and leaves the listing as it is.</summary>
public sealed class AcceptListingChangesUseCase(
    IListingChangeStore store,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    /// <param name="listingId">The listing.</param>
    /// <param name="moderatorUserId">Who decides.</param>
    /// <param name="lastAt">The latest change that the moderator was shown.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result> ExecuteAsync(Guid listingId, Guid moderatorUserId, DateTimeOffset lastAt, CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || moderatorUserId == Guid.Empty)
            return Result.Failure(ModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (!await store.ForgetAsync(listingId, lastAt, token))
                {
                    // Another moderator was faster, or the owner changed something meanwhile.
                    return await store.FindAsync(listingId, token) is null
                        ? Result.Success()
                        : Result.Failure(ModerationErrors.ConcurrentModification);
                }

                await log.AppendAsync(
                    ModerationLogEntries.Create(timeProvider.GetUtcNow(), moderatorUserId, ModerationLogAction.ListingChangesAccepted, ModerationLogSubject.Listing, listingId),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}
