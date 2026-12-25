using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpireStaleListingsUseCaseTests
{
    private static readonly TimeSpan Period = TimeSpan.FromDays(60);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 25, 3, 0, 0, TimeSpan.Zero));
    private readonly Listings _listings = new();
    private readonly InMemoryOwnerNoticeOutbox _notices = new();
    private readonly StaleListings _stale;

    public ExpireStaleListingsUseCaseTests() => _stale = new StaleListings(_listings);

    [Fact]
    public async Task Publishers_are_asked_to_confirm_a_week_before_the_period_ends_and_nothing_is_paused_unasked()
    {
        MarketListing longUnconfirmed = AddPublished(daysAgo: 90);
        MarketListing due = AddPublished(daysAgo: 54);
        MarketListing fresh = AddPublished(daysAgo: 52);
        MarketListing paused = AddPublished(daysAgo: 120);
        paused.Pause();

        ListingExpiryRun run = await CreateUseCase().ExecuteAsync(Period, 10);

        Assert.Equal(new ListingExpiryRun(2, 0, 0), run);
        foreach (MarketListing listing in new[] { longUnconfirmed, due })
            Assert.Equal((ListingStatus.Published, (DateTimeOffset?)_clock.GetUtcNow()), (listing.Status, listing.ConfirmationRequestedAt));
        Assert.Null(fresh.ConfirmationRequestedAt);
        Assert.Null(paused.ConfirmationRequestedAt);
        Assert.Equal(
            new[] { (longUnconfirmed.Id, OwnerNoticeKind.ListingConfirmationRequested), (due.Id, OwnerNoticeKind.ListingConfirmationRequested) }.Order(),
            _notices.Waiting.Select(item => (item.SubjectId, item.Kind)).Order());
    }

    [Fact]
    public async Task Listings_still_unconfirmed_a_week_after_the_request_are_paused_with_a_notice_each()
    {
        MarketListing askedLongAgo = AddPublished(daysAgo: 61, askedDaysAgo: 8);
        MarketListing askedLately = AddPublished(daysAgo: 61, askedDaysAgo: 6);

        ListingExpiryRun run = await CreateUseCase().ExecuteAsync(Period, 10);

        Assert.Equal(new ListingExpiryRun(0, 1, 0), run);
        Assert.Equal((ListingStatus.Paused, (DateTimeOffset?)_clock.GetUtcNow(), (DateTimeOffset?)null), (askedLongAgo.Status, askedLongAgo.ExpiredAt, askedLongAgo.ConfirmationRequestedAt));
        Assert.Equal(ListingStatus.Published, askedLately.Status);
        Assert.Equal([(askedLongAgo.Id, OwnerNoticeKind.ListingExpired)], _notices.Waiting.Select(item => (item.SubjectId, item.Kind)));
    }

    [Fact]
    public async Task Turning_expiry_on_long_after_the_last_confirmation_asks_first_and_pauses_a_week_later()
    {
        MarketListing listing = AddPublished(daysAgo: 200);
        ExpireStaleListingsUseCase useCase = CreateUseCase();

        Assert.Equal(new ListingExpiryRun(1, 0, 0), await useCase.ExecuteAsync(Period, 10));
        _clock.Advance(TimeSpan.FromDays(6));
        Assert.Equal(new ListingExpiryRun(0, 0, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal(ListingStatus.Published, listing.Status);

        _clock.Advance(TimeSpan.FromDays(2));
        Assert.Equal(new ListingExpiryRun(0, 1, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal(ListingStatus.Paused, listing.Status);
    }

    [Fact]
    public async Task Confirming_after_the_request_keeps_the_listing_shown()
    {
        MarketListing listing = AddPublished(daysAgo: 55);
        ExpireStaleListingsUseCase useCase = CreateUseCase();
        await useCase.ExecuteAsync(Period, 10);

        listing.ConfirmAvailable(_clock.GetUtcNow().AddDays(1));
        _clock.Advance(TimeSpan.FromDays(8));

        Assert.Equal(new ListingExpiryRun(0, 0, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)null), (listing.Status, listing.ConfirmationRequestedAt));
    }

    [Fact]
    public async Task Featuring_bought_after_the_request_calls_for_a_new_request_before_the_listing_is_paused()
    {
        MarketListing listing = AddPublished(daysAgo: 61, askedDaysAgo: 8);
        DateTimeOffset requestedAt = listing.ConfirmationRequestedAt!.Value;
        _stale.Feature(listing.Id, until: _clock.GetUtcNow().AddHours(-12));
        ExpireStaleListingsUseCase useCase = CreateUseCase();

        Assert.Equal(new ListingExpiryRun(0, 0, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)requestedAt), (listing.Status, listing.ConfirmationRequestedAt));

        // A week before the period ends again, counted from the end of the featuring.
        _clock.Advance(TimeSpan.FromDays(53));
        Assert.Equal(new ListingExpiryRun(1, 0, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal(_clock.GetUtcNow(), listing.ConfirmationRequestedAt);

        _clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal(new ListingExpiryRun(0, 1, 0), await useCase.ExecuteAsync(Period, 10));
        Assert.Equal(ListingStatus.Paused, listing.Status);
    }

    [Fact]
    public async Task A_run_changes_the_longest_unconfirmed_listings_up_to_its_maximum_in_each_step()
    {
        MarketListing[] asked = [AddPublished(daysAgo: 300, askedDaysAgo: 8), AddPublished(daysAgo: 200, askedDaysAgo: 8), AddPublished(daysAgo: 100, askedDaysAgo: 8)];
        MarketListing[] unasked = [AddPublished(daysAgo: 299), AddPublished(daysAgo: 199), AddPublished(daysAgo: 99)];

        ListingExpiryRun run = await CreateUseCase().ExecuteAsync(Period, 2);

        Assert.Equal(new ListingExpiryRun(2, 2, 0), run);
        Assert.Equal([ListingStatus.Paused, ListingStatus.Paused, ListingStatus.Published], asked.Select(listing => listing.Status));
        Assert.Equal([true, true, false], unasked.Select(listing => listing.ConfirmationRequestedAt is not null));
    }

    [Fact]
    public async Task A_listing_confirmed_featured_or_paused_after_it_was_found_is_left_as_it_is()
    {
        MarketListing confirmed = AddPublished(daysAgo: 90, askedDaysAgo: 8);
        MarketListing featured = AddPublished(daysAgo: 90, askedDaysAgo: 8);
        MarketListing paused = AddPublished(daysAgo: 90);
        _stale.AfterExpiryListing = () =>
        {
            confirmed.ConfirmAvailable(_clock.GetUtcNow());
            _stale.Feature(featured.Id, until: _clock.GetUtcNow().AddDays(7));
        };
        _stale.AfterRequestListing = paused.Pause;

        ListingExpiryRun run = await CreateUseCase().ExecuteAsync(Period, 10);

        Assert.Equal(new ListingExpiryRun(0, 0, 3), run);
        Assert.Equal(
            [ListingStatus.Published, ListingStatus.Published, ListingStatus.Paused],
            new[] { confirmed, featured, paused }.Select(listing => listing.Status));
        Assert.Null(paused.ExpiredAt);
        Assert.Empty(_notices.Items);
    }

    [Fact]
    public async Task A_listing_changed_concurrently_is_skipped_without_a_notice()
    {
        MarketListing asked = AddPublished(daysAgo: 90, askedDaysAgo: 8);
        MarketListing unasked = AddPublished(daysAgo: 90);
        _listings.RejectedSaves.UnionWith([asked.Id, unasked.Id]);

        ListingExpiryRun run = await CreateUseCase().ExecuteAsync(Period, 10);

        Assert.Equal(new ListingExpiryRun(0, 0, 2), run);
        Assert.Empty(_notices.Items);
    }

    [Fact]
    public async Task A_period_no_longer_than_the_notice_or_a_maximum_out_of_range_is_refused()
    {
        ExpireStaleListingsUseCase useCase = CreateUseCase();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => useCase.ExecuteAsync(ListingExpiryRules.ConfirmationNotice, 10));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => useCase.ExecuteAsync(Period, 0));
    }

    [Theory]
    [InlineData(10, null, null, 50)]
    [InlineData(55, null, null, 7)]
    [InlineData(58, null, -2, 5)]
    [InlineData(100, 3, null, 63)]
    [InlineData(100, -1, -2, 59)]
    public void The_time_to_confirm_by_is_the_end_of_the_period_and_never_sooner_than_a_week_after_the_request(
        int confirmedDaysAgo,
        int? featuredUntilDays,
        int? requestedDays,
        int expectedDays)
    {
        DateTimeOffset now = _clock.GetUtcNow();

        DateTimeOffset confirmBy = ListingExpiryRules.ConfirmBy(
            Period,
            now.AddDays(-confirmedDaysAgo),
            featuredUntilDays is { } until ? now.AddDays(until) : null,
            requestedDays is { } requested ? now.AddDays(requested) : null,
            now);

        Assert.Equal(now.AddDays(expectedDays), confirmBy);
    }

    private ExpireStaleListingsUseCase CreateUseCase() =>
        new(_stale, _listings, _notices, new StubMarketTransactionRunner(), _clock);

    private MarketListing AddPublished(int daysAgo, int? askedDaysAgo = null)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish(_clock.GetUtcNow().AddDays(-daysAgo));
        if (askedDaysAgo is { } asked)
            listing.RequestConfirmation(_clock.GetUtcNow().AddDays(-asked));
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private sealed class Listings : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public HashSet<Guid> RejectedSaves { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(!RejectedSaves.Contains(listing.Id));
    }

    /// <summary>Finds due listings the way the PostgreSQL query does, from the listings above.</summary>
    private sealed class StaleListings(Listings listings) : IStaleListingQuery
    {
        private readonly Dictionary<Guid, List<DateTimeOffset>> _promotionEnds = [];

        /// <summary>Runs once, after the listings due for expiry are found, to simulate changes before each is paused.</summary>
        public Action? AfterExpiryListing { get; set; }

        /// <summary>Runs once, after the listings due for a request are found.</summary>
        public Action? AfterRequestListing { get; set; }

        public void Feature(Guid listingId, DateTimeOffset until)
        {
            if (!_promotionEnds.TryGetValue(listingId, out List<DateTimeOffset>? ends))
                _promotionEnds[listingId] = ends = [];
            ends.Add(until);
        }

        public Task<IReadOnlyList<Guid>> ListDueForConfirmationRequestAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Guid> due = Due(since, take, listing =>
                listing.ConfirmationRequestedAt is not { } requestedAt || FeaturedSince(listing.Id, requestedAt));
            AfterRequestListing?.Invoke();
            AfterRequestListing = null;
            return Task.FromResult(due);
        }

        public Task<IReadOnlyList<Guid>> ListDueForExpiryAsync(DateTimeOffset since, DateTimeOffset askedBefore, int take, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Guid> due = Due(since, take, listing =>
                listing.ConfirmationRequestedAt is { } requestedAt && requestedAt < askedBefore && !FeaturedSince(listing.Id, requestedAt));
            AfterExpiryListing?.Invoke();
            AfterExpiryListing = null;
            return Task.FromResult(due);
        }

        public Task<bool> WasFeaturedSinceAsync(Guid listingId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(FeaturedSince(listingId, since));

        public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> FindFeaturedUntilAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("The expiry run does not read when featuring ends.");

        private bool FeaturedSince(Guid listingId, DateTimeOffset since) =>
            _promotionEnds.TryGetValue(listingId, out List<DateTimeOffset>? ends) && ends.Exists(end => end > since);

        private List<Guid> Due(DateTimeOffset since, int take, Func<MarketListing, bool> filter) =>
            [.. listings.Items.Values
                .Where(listing => listing.Status == ListingStatus.Published && listing.ConfirmedAt < since && !FeaturedSince(listing.Id, since))
                .Where(filter)
                .OrderBy(listing => listing.ConfirmedAt)
                .ThenBy(listing => listing.Id)
                .Take(take)
                .Select(listing => listing.Id)];
    }
}
