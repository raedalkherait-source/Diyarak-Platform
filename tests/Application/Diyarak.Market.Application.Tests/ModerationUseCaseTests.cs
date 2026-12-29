using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class ModerationUseCaseTests
{
    private static readonly Guid Moderator = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly Listings _listings = new();
    private readonly Reports _reports = new();
    private readonly RecordingModerationLog _log = new();
    private readonly InMemoryOwnerNoticeOutbox _notices = new();
    private readonly Promotions _promotions = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Visitor_can_report_only_public_listings()
    {
        MarketListing published = Add(publish: true);
        MarketListing draft = Add(publish: false);
        var useCase = new ReportListingUseCase(_listings, _reports, _timeProvider);

        Result<Guid> reported = await useCase.ExecuteAsync(published.Id, ListingReportReason.FraudOrScam, "طلب تحويل");

        Assert.True(reported.IsSuccess);
        Assert.Single(_reports.Items);
        Assert.Equal(ModerationErrors.ListingNotFound, (await useCase.ExecuteAsync(draft.Id, ListingReportReason.Other, null)).Error);
        Assert.Equal(ModerationErrors.InvalidRequest, (await useCase.ExecuteAsync(published.Id, (ListingReportReason)77, null)).Error);
    }

    [Fact]
    public async Task Reports_per_listing_are_capped_per_hour()
    {
        MarketListing listing = Add(publish: true);
        var useCase = new ReportListingUseCase(_listings, _reports, _timeProvider);

        for (int i = 0; i < ReportListingUseCase.MaximumReportsPerListingPerHour; i++)
            Assert.True((await useCase.ExecuteAsync(listing.Id, ListingReportReason.Duplicate, null)).IsSuccess);

        Assert.Equal(ModerationErrors.TooManyReports, (await useCase.ExecuteAsync(listing.Id, ListingReportReason.Duplicate, null)).Error);
    }

    [Fact]
    public async Task Queue_groups_open_reports_by_listing()
    {
        MarketListing first = Add(publish: true);
        MarketListing second = Add(publish: true);
        var report = new ReportListingUseCase(_listings, _reports, _timeProvider);
        await report.ExecuteAsync(first.Id, ListingReportReason.FraudOrScam, null);
        await report.ExecuteAsync(first.Id, ListingReportReason.IncorrectInformation, null);
        await report.ExecuteAsync(second.Id, ListingReportReason.Duplicate, null);

        IReadOnlyList<ModerationQueueItem> queue = await new ListModerationQueueUseCase(_listings, _reports).ExecuteAsync();

        Assert.Equal(2, queue.Count);
        Assert.Equal(2, queue.Single(item => item.Listing.Id == first.Id).OpenReports.Count);
    }

    [Fact]
    public async Task Suspend_hides_listing_and_resolves_open_reports()
    {
        MarketListing listing = Add(publish: true);
        await new ReportListingUseCase(_listings, _reports, _timeProvider).ExecuteAsync(listing.Id, ListingReportReason.FraudOrScam, null);
        ModerateListingUseCase moderate = CreateModerate();

        Result result = await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "احتيال مؤكد");

        Assert.True(result.IsSuccess);
        Assert.Equal(ListingStatus.Suspended, listing.Status);
        ListingReport report = Assert.Single(_reports.Items);
        Assert.Equal(ListingReportResolution.ListingSuspended, report.Resolution);
        Assert.Equal(Moderator, report.ResolvedByUserId);

        Assert.True((await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate)).IsSuccess);
        Assert.Equal(ListingStatus.Published, listing.Status);

        Assert.Equal(
            [(ModerationLogAction.ListingSuspended, "احتيال مؤكد", "resolvedReports=1"), (ModerationLogAction.ListingReinstated, null, null)],
            _log.Entries.Select(entry => (entry.Action, entry.Note, entry.Details)));
        Assert.All(_log.Entries, entry => Assert.Equal((ModerationLogSubject.Listing, listing.Id, Moderator, _timeProvider.GetUtcNow()), (entry.SubjectType, entry.SubjectId, entry.ModeratorUserId, entry.OccurredAt)));

        // Reinstated before the suspension notice went out: the listing is back as the owner left it.
        Assert.Empty(_notices.Items);
    }

    [Fact]
    public async Task Dismiss_resolves_reports_without_touching_listing()
    {
        MarketListing listing = Add(publish: true);
        await new ReportListingUseCase(_listings, _reports, _timeProvider).ExecuteAsync(listing.Id, ListingReportReason.Other, null);

        Assert.True((await CreateModerate().ExecuteAsync(listing.Id, Moderator, ModerationAction.DismissReports)).IsSuccess);

        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Equal(ListingReportResolution.Dismissed, Assert.Single(_reports.Items).Resolution);
        Assert.Empty(await new ListModerationQueueUseCase(_listings, _reports).ExecuteAsync());
        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal((ModerationLogAction.ListingReportsDismissed, "resolvedReports=1"), (entry.Action, entry.Details));
        Assert.Empty(_notices.Items);
    }

    [Fact]
    public async Task Owner_review_request_is_answered_by_keeping_the_listing_suspended()
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();
        var request = new RequestListingReviewUseCase(_listings, new StubMarketTransactionRunner(), _timeProvider);
        Assert.Equal(ModerationErrors.InvalidTransition, (await request.ExecuteAsync(listing.Id, listing.PublisherUserId)).Error);
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "صور مضللة");

        Assert.True((await request.ExecuteAsync(listing.Id, listing.PublisherUserId)).IsSuccess);
        DateTimeOffset requestedAt = _timeProvider.GetUtcNow();
        _timeProvider.Advance(TimeSpan.FromHours(1));
        Assert.True((await request.ExecuteAsync(listing.Id, listing.PublisherUserId)).IsSuccess);
        Assert.Equal(requestedAt, listing.ReviewRequestedAt);
        Assert.Equal(2, _listings.Saves); // The suspension and the first request; asking again saves nothing.

        Assert.True((await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.KeepSuspended, "الصورة الثانية لعقار آخر")).IsSuccess);

        Assert.Equal((ListingStatus.Suspended, "الصورة الثانية لعقار آخر", (DateTimeOffset?)null), (listing.Status, listing.ModerationNote, listing.ReviewRequestedAt));
        Assert.Equal(
            [(ModerationLogAction.ListingSuspended, "صور مضللة"), (ModerationLogAction.ListingKeptSuspended, "الصورة الثانية لعقار آخر")],
            _log.Entries.Select(entry => (entry.Action, entry.Note)));
        Assert.Null(_log.Entries[1].Details);

        // The owner has not heard of the suspension yet, so one suspension notice is still waiting.
        Assert.Equal((listing.Id, OwnerNoticeKind.ListingSuspended), _notices.Waiting.Select(item => (item.SubjectId, item.Kind)).Single());
    }

    [Fact]
    public async Task Only_the_owner_can_request_a_review_and_keeping_suspended_needs_a_note()
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();
        var request = new RequestListingReviewUseCase(_listings, new StubMarketTransactionRunner(), _timeProvider);
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "صور مضللة");

        Assert.Equal(ModerationErrors.ListingNotFound, (await request.ExecuteAsync(listing.Id, Guid.NewGuid())).Error);
        Assert.Equal(ModerationErrors.ListingNotFound, (await request.ExecuteAsync(Guid.NewGuid(), listing.PublisherUserId)).Error);
        Assert.Equal(ModerationErrors.InvalidRequest, (await request.ExecuteAsync(Guid.Empty, listing.PublisherUserId)).Error);
        Assert.Equal(ModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.KeepSuspended, " ")).Error);
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(Add(publish: true).Id, Moderator, ModerationAction.KeepSuspended, "x")).Error);
        Assert.Null(listing.ReviewRequestedAt);
        Assert.Single(_log.Entries);
    }

    [Fact]
    public async Task Invalid_moderation_requests_are_rejected()
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();

        Assert.Equal(ModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, " ")).Error);
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate)).Error);
        Assert.Equal(ModerationErrors.ListingNotFound, (await moderate.ExecuteAsync(Guid.NewGuid(), Moderator, ModerationAction.DismissReports)).Error);
        Assert.Equal(ModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(listing.Id, Guid.Empty, ModerationAction.DismissReports)).Error);
        Assert.Empty(_log.Entries);
        Assert.Empty(_notices.Items);
    }

    [Fact]
    public async Task Decisions_record_one_waiting_notice_per_listing()
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "صور مضللة");
        DateTimeOffset suspendedAt = _timeProvider.GetUtcNow();

        // The suspension notice went out; later decisions start a new one, and the latest wins.
        InMemoryOwnerNoticeOutbox.Item sent = Assert.Single(_notices.Items);
        (sent.ProcessedAt, sent.Outcome) = (suspendedAt, OwnerNoticeOutcome.Sent);
        _timeProvider.Advance(TimeSpan.FromHours(2));
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.KeepSuspended, "ما زال السعر خاطئاً");
        _timeProvider.Advance(TimeSpan.FromHours(1));
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate);

        InMemoryOwnerNoticeOutbox.Item waiting = Assert.Single(_notices.Waiting);
        Assert.Equal((listing.Id, OwnerNoticeKind.ListingReinstated, _timeProvider.GetUtcNow()), (waiting.SubjectId, waiting.Kind, waiting.RecordedAt));
        Assert.Equal(2, _notices.Items.Count);

        // Reinstating starts the confirmation period again (ADR-0110).
        Assert.Equal(_timeProvider.GetUtcNow(), listing.ConfirmedAt);
    }

    [Fact]
    public async Task Approving_publishes_a_waiting_listing_and_rejecting_returns_it_to_draft_with_a_note()
    {
        MarketListing approved = Add(publish: false);
        MarketListing rejected = Add(publish: false);
        DateTimeOffset submittedAt = _timeProvider.GetUtcNow();
        approved.SubmitForReview(submittedAt);
        rejected.SubmitForReview(submittedAt);
        _timeProvider.Advance(TimeSpan.FromHours(3));
        ModerateListingUseCase moderate = CreateModerate();

        Assert.Equal(ModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(rejected.Id, Moderator, ModerationAction.Reject, "  ")).Error);
        Assert.Equal(ModerationErrors.InvalidRequest, (await moderate.ExecuteAsync(rejected.Id, Moderator, ModerationAction.Reject, new string('x', MarketListing.MaximumModerationNoteLength + 1))).Error);
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(Add(publish: true).Id, Moderator, ModerationAction.Approve)).Error);
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(Add(publish: false).Id, Moderator, ModerationAction.Reject, "x")).Error);
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(approved.Id, Moderator, ModerationAction.Suspend, "x")).Error);
        Assert.Empty(_log.Entries);

        Assert.True((await moderate.ExecuteAsync(approved.Id, Moderator, ModerationAction.Approve)).IsSuccess);
        Assert.True((await moderate.ExecuteAsync(rejected.Id, Moderator, ModerationAction.Reject, "  الصور لعقار آخر  ")).IsSuccess);

        // Published when approved, not when sent: new-listing alerts and the newest-first order follow it.
        Assert.Equal((ListingStatus.Published, _timeProvider.GetUtcNow(), (DateTimeOffset?)null), (approved.Status, approved.PublishedAt, approved.ReviewRequestedAt));
        Assert.Equal((ListingStatus.Draft, "الصور لعقار آخر", (DateTimeOffset?)null), (rejected.Status, rejected.ModerationNote, rejected.ReviewRequestedAt));
        Assert.Equal(
            [(ModerationLogAction.ListingApproved, approved.Id, (string?)null), (ModerationLogAction.ListingRejected, rejected.Id, "الصور لعقار آخر")],
            _log.Entries.Select(entry => (entry.Action, entry.SubjectId, entry.Note)));
        Assert.Equal(
            [(approved.Id, OwnerNoticeKind.ListingApproved), (rejected.Id, OwnerNoticeKind.ListingRejected)],
            _notices.Waiting.Select(item => (item.SubjectId, item.Kind)).OrderBy(item => item.Kind));
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, false, false)]
    [InlineData(ReviewBeforePublicationMode.Off, true, false)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, false, true)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true, false)]
    [InlineData(ReviewBeforePublicationMode.All, true, true)]
    public async Task Review_policy_follows_its_mode_and_the_publishers_history(ReviewBeforePublicationMode mode, bool publishedBefore, bool expected)
    {
        var policy = new ReviewBeforePublicationPolicy(mode, new History(publishedBefore));

        Assert.Equal(expected, await policy.RequiresReviewAsync(Guid.NewGuid()));
    }

    [Fact]
    public void Review_policy_refuses_an_unknown_mode() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReviewBeforePublicationPolicy((ReviewBeforePublicationMode)9, new History(false)));

    [Theory]
    [InlineData(true, 72)]
    [InlineData(false, 0)]
    public async Task Featured_time_that_passed_during_a_suspension_is_decided_on_when_reinstating(bool giveBack, int hours)
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "خطأ");
        DateTimeOffset suspendedAt = _timeProvider.GetUtcNow();
        _timeProvider.Advance(TimeSpan.FromDays(1));
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.KeepSuspended, "ما زال");
        _timeProvider.Advance(TimeSpan.FromDays(2));
        _promotions.Featured = true;

        Assert.Equal(ModerationErrors.FeaturedTimeUndecided, (await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate)).Error);
        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.True((await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate, returnFeaturedTime: giveBack)).IsSuccess);

        Assert.Equal(suspendedAt, _promotions.AskedFrom);
        Assert.Equal(TimeSpan.FromHours(hours), _promotions.GivenBack);
        Assert.Equal(giveBack ? "featuredHoursReturned=72" : null, _log.Entries[^1].Details);
        // Nothing can be given back twice.
        Assert.Equal(ModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate, returnFeaturedTime: true)).Error);
        Assert.Equal(TimeSpan.FromHours(hours), _promotions.GivenBack);
    }

    [Fact]
    public async Task Minutes_of_featured_time_are_not_asked_about()
    {
        MarketListing listing = Add(publish: true);
        ModerateListingUseCase moderate = CreateModerate();
        await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Suspend, "خطأ");
        _promotions.Featured = true;
        _timeProvider.Advance(TimeSpan.FromMinutes(59));

        Assert.True((await moderate.ExecuteAsync(listing.Id, Moderator, ModerationAction.Reinstate)).IsSuccess);
        Assert.Equal(TimeSpan.Zero, _promotions.GivenBack);
    }

    private sealed class Promotions : IListingPromotionStore
    {
        /// <summary>Whether the listing is featured the whole time.</summary>
        public bool Featured { get; set; }

        public DateTimeOffset AskedFrom { get; private set; }

        public TimeSpan GivenBack { get; private set; }

        public Task<DateTimeOffset?> FindActiveUntilAsync(Guid listingId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task AddAsync(Guid listingId, Guid orderId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<TimeSpan> FindPassedAsync(Guid listingId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default)
        {
            AskedFrom = from;
            return Task.FromResult(Featured ? to - from : TimeSpan.Zero);
        }

        public Task GiveBackAsync(Guid listingId, TimeSpan time, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            GivenBack += time;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<FeaturedPeriodEnd>> ListEndsAsync(Guid publisherUserId, DateTimeOffset from, DateTimeOffset to, int take, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class History(bool publishedBefore) : IPublicationHistory
    {
        public Task<bool> HasPublishedAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(publishedBefore);
    }

    private ModerateListingUseCase CreateModerate() => new(_listings, _reports, new StubMarketTransactionRunner(), _log, _notices, _timeProvider, new InMemoryListingChanges(), _promotions);

    private MarketListing Add(bool publish)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        if (publish)
            listing.Publish();
        _listings.Items[listing.Id] = listing;
        return listing;
    }



    private sealed class Listings : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public int Saves { get; private set; }

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.FromResult(true);
        }
    }

    private sealed class Reports : IListingReportRepository
    {
        public List<ListingReport> Items { get; } = [];

        public Task AddAsync(ListingReport report, CancellationToken cancellationToken = default)
        {
            Items.Add(report);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ListingReport>> ListOpenAsync(int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingReport>>([.. Items.Where(report => report.IsOpen).Skip(skip).Take(take)]);

        public Task<IReadOnlyList<ListingReport>> ListOpenByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingReport>>([.. Items.Where(report => report.IsOpen && report.ListingId == listingId)]);

        public Task<int> CountRecentAsync(Guid listingId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(report => report.ListingId == listingId && report.CreatedAt >= since));

        public Task SaveResolutionsAsync(IReadOnlyCollection<ListingReport> reports, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
