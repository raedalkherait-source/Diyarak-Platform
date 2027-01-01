using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class ListingChangeTests
{
    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, true, false)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true, true)]
    [InlineData(ReviewBeforePublicationMode.All, true, true)]
    [InlineData(ReviewBeforePublicationMode.All, false, false)]
    public async Task Only_what_visitors_saw_already_is_noted_and_only_with_review_on(ReviewBeforePublicationMode mode, bool published, bool noted)
    {
        MarketListing listing = Create(published);
        var store = new InMemoryListingChanges();
        var recorder = new ListingChangeRecorder(mode, store, TimeProvider.System);

        await recorder.RecordAsync(listing, ListingChange.None, null);
        Assert.Empty(store.Recorded);
        await recorder.RecordAsync(listing, ListingChange.Photos, null);
        Assert.Equal(noted ? [(listing.Id, ListingChange.Photos)] : [], store.Recorded);
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, true, true, true)]
    [InlineData(ReviewBeforePublicationMode.Off, true, false, false)]
    [InlineData(ReviewBeforePublicationMode.Off, false, true, false)]
    // Noted before the photo was added.
    [InlineData(ReviewBeforePublicationMode.All, true, true, false)]
    public async Task Photos_that_would_have_held_back_a_draft_are_noted_also_with_review_off(ReviewBeforePublicationMode mode, bool published, bool takenDown, bool noted)
    {
        MarketListing listing = Create(published);
        var store = new InMemoryListingChanges();

        await new ListingChangeRecorder(mode, store, TimeProvider.System, new Copies(takenDown)).RecordCopiedPhotosAsync(listing);

        Assert.Equal(noted ? [(listing.Id, ListingChange.Photos)] : [], store.Recorded);
    }

    private static MarketListing Create(bool published)
    {
        var listing = new MarketListing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("شقة"));
        listing.SetPrice(ListingPrice.OnRequest());
        if (published)
            listing.Publish(DateTimeOffset.UtcNow);
        return listing;
    }

    private sealed class Copies(bool takenDown) : IPhotoCopyStore
    {
        public Task<IReadOnlyList<PhotoCopy>> ListCopiesAsync(Guid listingId, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PhotoCopy>>([]);

        public Task<IReadOnlyList<StoppedPhotoUse>> ListStoppedAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StoppedPhotoUse>>([]);

        public Task<IReadOnlyList<OwnPhotoCopy>> ListOwnAsync(IReadOnlyCollection<Guid> listingIds, bool onlyTakenDown = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OwnPhotoCopy>>(takenDown ? [new(listingIds.Single(), Guid.NewGuid(), null, ListingStatus.Suspended, true, 1)] : []);
    }
}

internal sealed class InMemoryListingChanges : IListingChangeStore
{
    public List<(Guid Id, ListingChange What)> Recorded { get; } = [];

    public Task RecordAsync(Guid listingId, ListingChange what, string? previousHeadline, DateTimeOffset at, CancellationToken cancellationToken = default)
    {
        Recorded.Add((listingId, what));
        return Task.CompletedTask;
    }

    public Task RecordPropertyAsync(Guid propertyId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        RecordAsync(propertyId, ListingChange.Property, null, at, cancellationToken);

    public Task<ListingChanges?> FindAsync(Guid listingId, CancellationToken cancellationToken = default) => Task.FromResult<ListingChanges?>(null);

    public Task<IReadOnlyList<ListingChanges>> ListPublishedAsync(int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ListingChanges>>([]);

    public Task<bool> ForgetAsync(Guid listingId, DateTimeOffset? lastAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(Recorded.RemoveAll(item => item.Id == listingId) > 0);
}
