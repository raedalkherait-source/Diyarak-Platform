using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class OwnerNoticeTests
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromHours(72);

    private readonly Listings _listings = new();
    private readonly InMemoryOwnerNoticeOutbox _outbox = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(null, OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingSuspended)]
    [InlineData(null, OwnerNoticeKind.ListingKeptSuspended, OwnerNoticeKind.ListingKeptSuspended)]
    [InlineData(null, OwnerNoticeKind.ListingReinstated, OwnerNoticeKind.ListingReinstated)]
    [InlineData(OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingKeptSuspended, OwnerNoticeKind.ListingSuspended)]
    [InlineData(OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingReinstated, null)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, OwnerNoticeKind.ListingKeptSuspended, OwnerNoticeKind.ListingKeptSuspended)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, OwnerNoticeKind.ListingReinstated, OwnerNoticeKind.ListingReinstated)]
    [InlineData(OwnerNoticeKind.ListingReinstated, OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingSuspended)]
    public void A_new_decision_merges_into_the_waiting_notice(OwnerNoticeKind? waiting, OwnerNoticeKind decision, OwnerNoticeKind? expected) =>
        Assert.Equal(expected, OwnerNoticeRules.Merge(waiting, decision));

    [Theory]
    [InlineData(OwnerNoticeKind.ListingSuspended, ListingStatus.Suspended, true)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, ListingStatus.Suspended, true)]
    [InlineData(OwnerNoticeKind.ListingReinstated, ListingStatus.Published, true)]
    [InlineData(OwnerNoticeKind.ListingSuspended, ListingStatus.Closed, false)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, ListingStatus.Published, false)]
    [InlineData(OwnerNoticeKind.ListingReinstated, ListingStatus.Paused, false)]
    [InlineData(OwnerNoticeKind.ListingReinstated, ListingStatus.Suspended, false)]
    public void A_notice_applies_only_while_the_listing_is_in_the_state_it_describes(OwnerNoticeKind kind, ListingStatus status, bool expected) =>
        Assert.Equal(expected, OwnerNoticeRules.StillApplies(kind, status));

    [Fact]
    public async Task Waiting_notices_go_to_the_publisher_oldest_first_and_are_marked_before_sending()
    {
        MarketListing first = AddSuspended();
        MarketListing second = AddSuspended();
        await Record(second, OwnerNoticeKind.ListingSuspended);
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        await Record(first, OwnerNoticeKind.ListingSuspended);
        _notifier.OnNotify = listingId => Assert.Equal(OwnerNoticeOutcome.Sent, _outbox.Items.Single(item => item.ListingId == listingId).Outcome);

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(2, 0, 0, 0), run);
        Assert.Equal(
            [(second.PublisherUserId, second.Id, OwnerNoticeKind.ListingSuspended), (first.PublisherUserId, first.Id, OwnerNoticeKind.ListingSuspended)],
            _notifier.Sent);
        Assert.Empty(_outbox.Waiting);
        Assert.Equal(0, (await CreateSend().ExecuteAsync(10, MaximumAge)).Sent);
    }

    [Fact]
    public async Task Each_run_sends_at_most_the_maximum_and_leaves_the_rest_waiting()
    {
        for (int index = 0; index < 3; index++)
        {
            await Record(AddSuspended(), OwnerNoticeKind.ListingSuspended);
            _timeProvider.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(2, (await CreateSend().ExecuteAsync(2, MaximumAge)).Sent);
        Assert.Single(_outbox.Waiting);
        Assert.Equal(1, (await CreateSend().ExecuteAsync(2, MaximumAge)).Sent);
    }

    [Fact]
    public async Task Notices_for_listings_that_changed_since_the_decision_are_not_sent()
    {
        MarketListing withdrawn = AddSuspended();
        await Record(withdrawn, OwnerNoticeKind.ListingSuspended);
        withdrawn.Close(ListingClosureReason.Withdrawn);
        MarketListing gone = AddSuspended();
        await Record(gone, OwnerNoticeKind.ListingSuspended);
        _listings.Items.Remove(gone.Id);

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(0, 0, 2, 0), run);
        Assert.Empty(_notifier.Sent);
        Assert.All(_outbox.Items, item => Assert.Equal(OwnerNoticeOutcome.Outdated, item.Outcome));
    }

    [Fact]
    public async Task Publishers_without_a_verified_phone_are_recorded_as_unreachable()
    {
        MarketListing listing = AddSuspended();
        await Record(listing, OwnerNoticeKind.ListingSuspended);
        _notifier.Reachable = false;

        Assert.Equal(new OwnerNoticeRun(0, 1, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(OwnerNoticeOutcome.Unreachable, Assert.Single(_outbox.Items).Outcome);
    }

    [Fact]
    public async Task Notices_older_than_the_maximum_age_expire_instead_of_being_sent()
    {
        MarketListing old = AddSuspended();
        await Record(old, OwnerNoticeKind.ListingSuspended);
        _timeProvider.Advance(MaximumAge + TimeSpan.FromMinutes(1));
        MarketListing recent = AddSuspended();
        await Record(recent, OwnerNoticeKind.ListingSuspended);

        Assert.Equal(new OwnerNoticeRun(1, 0, 0, 1), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(recent.Id, Assert.Single(_notifier.Sent).ListingId);
        Assert.Equal(OwnerNoticeOutcome.Expired, _outbox.Items.Single(item => item.ListingId == old.Id).Outcome);
    }

    [Fact]
    public async Task A_notice_changed_by_a_decision_after_it_was_read_waits_for_the_next_run()
    {
        MarketListing listing = AddSuspended();
        await Record(listing, OwnerNoticeKind.ListingKeptSuspended);
        _outbox.BeforeComplete = _ =>
        {
            _outbox.BeforeComplete = null;
            listing.Reinstate();
            _outbox.RecordAsync(listing.Id, OwnerNoticeKind.ListingReinstated, _timeProvider.GetUtcNow()).GetAwaiter().GetResult();
        };

        Assert.Equal(new OwnerNoticeRun(0, 0, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Empty(_notifier.Sent);

        Assert.Equal(1, (await CreateSend().ExecuteAsync(10, MaximumAge)).Sent);
        Assert.Equal(OwnerNoticeKind.ListingReinstated, Assert.Single(_notifier.Sent).Kind);
    }

    [Fact]
    public async Task Run_limits_must_be_positive()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateSend().ExecuteAsync(0, MaximumAge));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateSend().ExecuteAsync(1, TimeSpan.Zero));
    }

    private SendOwnerNoticesUseCase CreateSend() => new(_outbox, _listings, _notifier, _timeProvider);

    private Task Record(MarketListing listing, OwnerNoticeKind kind) => _outbox.RecordAsync(listing.Id, kind, _timeProvider.GetUtcNow());

    private MarketListing AddSuspended()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish();
        listing.Suspend("صور مضللة");
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private sealed class RecordingNotifier : IOwnerNoticeNotifier
    {
        public List<(Guid PublisherUserId, Guid ListingId, OwnerNoticeKind Kind)> Sent { get; } = [];

        public bool Reachable { get; set; } = true;

        public Action<Guid>? OnNotify { get; set; }

        public Task<bool> NotifyAsync(Guid publisherUserId, Guid listingId, OwnerNoticeKind kind, CancellationToken cancellationToken = default)
        {
            OnNotify?.Invoke(listingId);
            if (Reachable)
                Sent.Add((publisherUserId, listingId, kind));

            return Task.FromResult(Reachable);
        }
    }

    private sealed class Listings : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
