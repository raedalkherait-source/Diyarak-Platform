using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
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
    private readonly Agencies _agencies = new();
    private readonly Packages _packages = new();
    private readonly OffPlanProjectTests.InMemoryProjectRepo _projects = new();
    private readonly ContractorTests.InMemoryContractorRepo _contractors = new();
    private readonly InMemoryPublishingStops _stops = new();
    private readonly ReviewTests.InMemoryReviewRepo _reviews = new();
    private readonly InMemoryOwnerNoticeOutbox _outbox = new();
    private readonly ReviewEmails _reviewEmails = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly PaymentUseCaseTests.Orders _orders = new();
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
    [InlineData(OwnerNoticeKind.ListingRejected, OwnerNoticeKind.ListingApproved, OwnerNoticeKind.ListingApproved)]
    [InlineData(OwnerNoticeKind.ListingApproved, OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingSuspended)]
    [InlineData(null, OwnerNoticeKind.AgencyVerified, OwnerNoticeKind.AgencyVerified)]
    [InlineData(OwnerNoticeKind.AgencyRejected, OwnerNoticeKind.AgencyVerified, OwnerNoticeKind.AgencyVerified)]
    [InlineData(OwnerNoticeKind.AgencyVerified, OwnerNoticeKind.AgencyRejected, OwnerNoticeKind.AgencyRejected)]
    [InlineData(null, OwnerNoticeKind.AgencyPackageRevoked, OwnerNoticeKind.AgencyPackageRevoked)]
    [InlineData(OwnerNoticeKind.AgencyPackageAssigned, OwnerNoticeKind.AgencyPackageRevoked, null)]
    [InlineData(null, OwnerNoticeKind.ProjectSuspended, OwnerNoticeKind.ProjectSuspended)]
    [InlineData(OwnerNoticeKind.ContractorSuspended, OwnerNoticeKind.ContractorKeptSuspended, OwnerNoticeKind.ContractorSuspended)]
    [InlineData(OwnerNoticeKind.ContractorSuspended, OwnerNoticeKind.ContractorReinstated, null)]
    [InlineData(OwnerNoticeKind.AgencySuspended, OwnerNoticeKind.AgencyKeptSuspended, OwnerNoticeKind.AgencySuspended)]
    [InlineData(OwnerNoticeKind.AgencySuspended, OwnerNoticeKind.AgencyReinstated, null)]
    [InlineData(OwnerNoticeKind.ProjectSuspended, OwnerNoticeKind.ProjectKeptSuspended, OwnerNoticeKind.ProjectSuspended)]
    [InlineData(OwnerNoticeKind.ProjectSuspended, OwnerNoticeKind.ProjectReinstated, null)]
    [InlineData(OwnerNoticeKind.PublishingStopped, OwnerNoticeKind.PublishingAllowed, null)]
    [InlineData(OwnerNoticeKind.ProjectKeptSuspended, OwnerNoticeKind.ProjectReinstated, OwnerNoticeKind.ProjectReinstated)]
    public void A_new_decision_merges_into_the_waiting_notice(OwnerNoticeKind? waiting, OwnerNoticeKind decision, OwnerNoticeKind? expected) =>
        Assert.Equal(expected, OwnerNoticeRules.Merge(waiting, decision));

    [Theory]
    [InlineData(OwnerNoticeKind.ListingSuspended, "suspended", true)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, "suspended", true)]
    [InlineData(OwnerNoticeKind.ListingReinstated, "published", true)]
    [InlineData(OwnerNoticeKind.ListingSuspended, "closed", false)]
    [InlineData(OwnerNoticeKind.ListingKeptSuspended, "published", false)]
    [InlineData(OwnerNoticeKind.ListingReinstated, "paused", false)]
    [InlineData(OwnerNoticeKind.ListingReinstated, "suspended", false)]
    [InlineData(OwnerNoticeKind.ListingApproved, "published", true)]
    [InlineData(OwnerNoticeKind.ListingApproved, "paused", false)]
    [InlineData(OwnerNoticeKind.ListingRejected, "rejected", true)]
    [InlineData(OwnerNoticeKind.ListingRejected, "draft", false)]
    [InlineData(OwnerNoticeKind.ListingRejected, "pending", false)]
    [InlineData(OwnerNoticeKind.ListingSuspended, "pending", false)]
    [InlineData(OwnerNoticeKind.ListingExpired, "expired", true)]
    [InlineData(OwnerNoticeKind.ListingExpired, "paused", false)]
    [InlineData(OwnerNoticeKind.ListingExpired, "paused after resuming", false)]
    [InlineData(OwnerNoticeKind.ListingExpired, "published", false)]
    [InlineData(OwnerNoticeKind.ListingExpired, "closed", false)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "asked", true)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "published", false)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "confirmed after asking", false)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "expired", false)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, "paused", false)]
    public void A_notice_applies_only_while_the_listing_is_in_the_state_it_describes(OwnerNoticeKind kind, string state, bool expected) =>
        Assert.Equal(expected, OwnerNoticeRules.StillApplies(kind, ListingIn(state)));

    [Theory]
    [InlineData(OwnerNoticeKind.AgencyVerified, AgencyVerificationStatus.Verified, true)]
    [InlineData(OwnerNoticeKind.AgencyRejected, AgencyVerificationStatus.Rejected, true)]
    [InlineData(OwnerNoticeKind.AgencyVerified, AgencyVerificationStatus.None, false)]
    [InlineData(OwnerNoticeKind.AgencyRejected, AgencyVerificationStatus.Pending, false)]
    [InlineData(OwnerNoticeKind.ListingSuspended, AgencyVerificationStatus.Verified, false)]
    public void A_notice_applies_only_while_the_agency_is_in_the_state_it_describes(OwnerNoticeKind kind, AgencyVerificationStatus status, bool expected) =>
        Assert.Equal(expected, OwnerNoticeRules.StillApplies(kind, status));

    [Fact]
    public void A_notice_applies_only_while_the_package_is_in_the_state_it_describes()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        AgencyPackage active = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 50, now.AddDays(30), null, now.AddDays(-1));
        AgencyPackage revoked = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 50, now.AddDays(30), null, now.AddDays(-1));
        revoked.Revoke(now);
        AgencyPackage expired = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 50, now.AddDays(1), null, now.AddDays(-1));

        Assert.True(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageAssigned, active, now));
        Assert.False(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageAssigned, revoked, now));
        Assert.False(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageAssigned, expired, now.AddDays(2)));
        Assert.True(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageRevoked, revoked, now));
        Assert.False(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageRevoked, active, now));
        Assert.True(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageEnding, active, now));
        Assert.False(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageEnding, revoked, now));
        Assert.False(OwnerNoticeRules.StillApplies(OwnerNoticeKind.AgencyPackageEnding, expired, now.AddDays(2)));
    }

    [Theory]
    [InlineData(OwnerNoticeKind.ListingSuspended, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.ListingReinstated, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.ListingApproved, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.ListingRejected, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.ListingExpired, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.ListingConfirmationRequested, OwnerNoticeSubject.Listing)]
    [InlineData(OwnerNoticeKind.AgencyVerified, OwnerNoticeSubject.Agency)]
    [InlineData(OwnerNoticeKind.AgencyRejected, OwnerNoticeSubject.Agency)]
    [InlineData(OwnerNoticeKind.AgencyPackageAssigned, OwnerNoticeSubject.AgencyPackage)]
    [InlineData(OwnerNoticeKind.AgencyPackageRevoked, OwnerNoticeSubject.AgencyPackage)]
    [InlineData(OwnerNoticeKind.AgencyPackageEnding, OwnerNoticeSubject.AgencyPackage)]
    public void The_kind_says_what_the_notice_is_about(OwnerNoticeKind kind, OwnerNoticeSubject subject) =>
        Assert.Equal(subject, OwnerNoticeRules.SubjectOf(kind));

    [Fact]
    public void A_decision_never_merges_with_a_notice_about_another_kind_of_subject() =>
        Assert.Throws<ArgumentException>(() => OwnerNoticeRules.Merge(OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.AgencyVerified));

    [Fact]
    public async Task Agency_and_package_notices_go_to_the_agency_owner()
    {
        Agency verified = AddAgency(verify: true);
        AgencyPackage package = AddPackage(verified);
        await _outbox.RecordAsync(verified.Id, OwnerNoticeKind.AgencyVerified, _timeProvider.GetUtcNow());
        _timeProvider.Advance(TimeSpan.FromMinutes(1));
        await _outbox.RecordAsync(package.Id, OwnerNoticeKind.AgencyPackageAssigned, _timeProvider.GetUtcNow());

        Assert.Equal(new OwnerNoticeRun(2, 0, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(
            [(verified.OwnerUserId, verified.Id, OwnerNoticeKind.AgencyVerified), (verified.OwnerUserId, package.Id, OwnerNoticeKind.AgencyPackageAssigned)],
            _notifier.Sent);
    }

    [Fact]
    public async Task Agency_and_package_notices_that_no_longer_apply_are_not_sent()
    {
        // Rejected, but the owner fixed the number and asked again before the run.
        Agency askedAgain = AddAgency(verify: false);
        askedAgain.Reject("الرقم غير صحيح");
        await _outbox.RecordAsync(askedAgain.Id, OwnerNoticeKind.AgencyRejected, _timeProvider.GetUtcNow());
        askedAgain.RequestVerification("DM-2");

        // A package of an agency that closed meanwhile, and one that expired before the run.
        Agency closed = AddAgency(verify: true);
        AgencyPackage orphan = AddPackage(closed);
        await _outbox.RecordAsync(orphan.Id, OwnerNoticeKind.AgencyPackageAssigned, _timeProvider.GetUtcNow());
        _agencies.Items.Remove(closed.Id);
        AgencyPackage shortLived = AddPackage(AddAgency(verify: true), days: 1);
        await _outbox.RecordAsync(shortLived.Id, OwnerNoticeKind.AgencyPackageAssigned, _timeProvider.GetUtcNow());
        _timeProvider.Advance(TimeSpan.FromHours(25));

        Assert.Equal(new OwnerNoticeRun(0, 0, 3, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Empty(_notifier.Sent);
    }

    [Fact]
    public async Task Requests_to_confirm_several_listings_of_one_owner_are_one_message()
    {
        var owner = Guid.NewGuid();
        MarketListing[] asked = [AddAsked(owner), AddAsked(owner), AddAsked(owner)];
        MarketListing other = AddAsked(Guid.NewGuid());
        MarketListing confirmed = AddAsked(owner);
        foreach (MarketListing listing in (MarketListing[])[.. asked, other, confirmed])
        {
            await Record(listing, OwnerNoticeKind.ListingConfirmationRequested);
            _timeProvider.Advance(TimeSpan.FromMinutes(1));
        }

        confirmed.ConfirmAvailable(_timeProvider.GetUtcNow());

        Assert.Equal(new OwnerNoticeRun(2, 0, 1, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(
            [(owner, asked[0].Id, OwnerNoticeKind.ListingConfirmationRequested), (other.PublisherUserId, other.Id, OwnerNoticeKind.ListingConfirmationRequested)],
            _notifier.Sent);
        Assert.Equal([3, 1], _notifier.Counts);
        Assert.Empty(_outbox.Waiting);
    }

    [Fact]
    public async Task A_shared_message_counts_only_what_this_run_marked_and_reports_all_of_it_unreachable()
    {
        var owner = Guid.NewGuid();
        MarketListing[] asked = [AddAsked(owner), AddAsked(owner), AddAsked(owner)];
        foreach (MarketListing listing in asked)
            await Record(listing, OwnerNoticeKind.ListingConfirmationRequested);

        // Another run takes one of them first.
        _outbox.BeforeComplete = notice =>
        {
            if (notice.SubjectId == asked[1].Id)
                _outbox.Items.Single(item => item.Id == notice.Id).ProcessedAt = _timeProvider.GetUtcNow();
        };
        _notifier.Delivery = MessageDelivery.Unreachable;

        Assert.Equal(new OwnerNoticeRun(0, 2, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(2, _outbox.Items.Count(item => item.Outcome == OwnerNoticeOutcome.Unreachable));
    }

    [Fact]
    public async Task Decisions_on_several_listings_of_one_owner_stay_separate_messages()
    {
        MarketListing first = AddSuspended();
        MarketListing second = AddSuspended(first.PublisherUserId);
        await Record(first, OwnerNoticeKind.ListingSuspended);
        await Record(second, OwnerNoticeKind.ListingSuspended);

        Assert.Equal(2, (await CreateSend().ExecuteAsync(10, MaximumAge)).Sent);
        Assert.Equal([1, 1], _notifier.Counts);
    }

    [Fact]
    public async Task An_ending_package_is_told_unless_a_longer_one_came()
    {
        AgencyPackage ending = AddPackage(AddAgency(verify: true), days: 5);
        AgencyPackage followed = AddPackage(AddAgency(verify: true), days: 5);
        await _outbox.RecordAsync(ending.Id, OwnerNoticeKind.AgencyPackageEnding, _timeProvider.GetUtcNow());
        await _outbox.RecordAsync(followed.Id, OwnerNoticeKind.AgencyPackageEnding, _timeProvider.GetUtcNow());
        AddPackage(_agencies.Items[followed.AgencyId], days: 90);

        Assert.Equal(new OwnerNoticeRun(1, 0, 1, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(ending.Id, Assert.Single(_notifier.Sent).SubjectId);
    }

    [Fact]
    public async Task Ending_packages_are_announced_a_week_ahead()
    {
        var query = new EndingPackages { Found = { Guid.NewGuid(), Guid.NewGuid() } };
        DateTimeOffset now = _timeProvider.GetUtcNow();

        Assert.Equal(2, await new AnnounceEndingPackagesUseCase(query, _outbox, _timeProvider).ExecuteAsync(10));

        Assert.Equal((now, now.AddDays(7), now.AddDays(-7), 10), query.Asked);
        Assert.Equal(query.Found, _outbox.Waiting.Select(item => item.SubjectId));
        Assert.All(_outbox.Waiting, item => Assert.Equal(OwnerNoticeKind.AgencyPackageEnding, item.Kind));
    }

    [Fact]
    public async Task Waiting_notices_go_to_the_publisher_oldest_first_and_are_marked_before_sending()
    {
        MarketListing first = AddSuspended();
        MarketListing second = AddSuspended();
        await Record(second, OwnerNoticeKind.ListingSuspended);
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        await Record(first, OwnerNoticeKind.ListingSuspended);
        _notifier.OnNotify = listingId => Assert.Equal(OwnerNoticeOutcome.Sent, _outbox.Items.Single(item => item.SubjectId == listingId).Outcome);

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
    public async Task A_rejection_is_not_sent_once_the_draft_was_sent_again_and_withdrawn_from_review()
    {
        MarketListing stillRejected = AddRejected();
        await Record(stillRejected, OwnerNoticeKind.ListingRejected);
        MarketListing withdrawn = AddRejected();
        await Record(withdrawn, OwnerNoticeKind.ListingRejected);
        withdrawn.SubmitForReview(_timeProvider.GetUtcNow());
        withdrawn.WithdrawFromReview();

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(1, 0, 1, 0), run);
        Assert.Equal((stillRejected.PublisherUserId, stillRejected.Id, OwnerNoticeKind.ListingRejected), Assert.Single(_notifier.Sent));
    }

    [Fact]
    public async Task An_expiry_notice_is_sent_only_while_the_listing_stays_paused_by_it()
    {
        MarketListing expired = AddExpired();
        await Record(expired, OwnerNoticeKind.ListingExpired);
        MarketListing resumed = AddExpired();
        await Record(resumed, OwnerNoticeKind.ListingExpired);
        resumed.Resume(_timeProvider.GetUtcNow());

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(1, 0, 1, 0), run);
        Assert.Equal((expired.PublisherUserId, expired.Id, OwnerNoticeKind.ListingExpired), Assert.Single(_notifier.Sent));
    }

    [Fact]
    public async Task A_request_to_confirm_is_sent_only_until_the_publisher_confirms_the_listing()
    {
        MarketListing asked = AddAsked();
        await Record(asked, OwnerNoticeKind.ListingConfirmationRequested);
        MarketListing confirmed = AddAsked();
        await Record(confirmed, OwnerNoticeKind.ListingConfirmationRequested);
        confirmed.ConfirmAvailable(_timeProvider.GetUtcNow());

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(1, 0, 1, 0), run);
        Assert.Equal((asked.PublisherUserId, asked.Id, OwnerNoticeKind.ListingConfirmationRequested), Assert.Single(_notifier.Sent));
    }

    [Fact]
    public async Task Publishers_without_a_verified_email_are_recorded_as_unreachable()
    {
        MarketListing listing = AddSuspended();
        await Record(listing, OwnerNoticeKind.ListingSuspended);
        _notifier.Delivery = MessageDelivery.Unreachable;

        Assert.Equal(new OwnerNoticeRun(0, 1, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(OwnerNoticeOutcome.Unreachable, Assert.Single(_outbox.Items).Outcome);
    }

    [Fact]
    public async Task Notices_that_did_not_go_out_wait_again_and_a_server_that_takes_nothing_ends_the_run()
    {
        for (int index = 0; index < 5; index++)
        {
            await Record(AddSuspended(), OwnerNoticeKind.ListingSuspended);
            _timeProvider.Advance(TimeSpan.FromMinutes(1));
        }
        DateTimeOffset[] recorded = [.. _outbox.Waiting.Select(item => item.RecordedAt)];

        _notifier.Delivery = MessageDelivery.Deferred;
        Assert.Equal(new OwnerNoticeRun(0, 0, 0, 0, Deferred: 3), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal(3, _notifier.Tries);
        Assert.Equal(recorded, _outbox.Waiting.Select(item => item.RecordedAt));

        _notifier.Delivery = MessageDelivery.Sent;
        Assert.Equal(new OwnerNoticeRun(5, 0, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
    }

    [Fact]
    public async Task All_notices_of_a_shared_message_wait_again()
    {
        MarketListing first = AddAsked();
        MarketListing second = AddAsked(first.PublisherUserId);
        await Record(first, OwnerNoticeKind.ListingConfirmationRequested);
        await Record(second, OwnerNoticeKind.ListingConfirmationRequested);

        _notifier.Delivery = MessageDelivery.Deferred;
        Assert.Equal(new OwnerNoticeRun(0, 0, 0, 0, Deferred: 2), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal((1, 2), (_notifier.Tries, _outbox.Waiting.Count()));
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
        Assert.Equal(recent.Id, Assert.Single(_notifier.Sent).SubjectId);
        Assert.Equal(OwnerNoticeOutcome.Expired, _outbox.Items.Single(item => item.SubjectId == old.Id).Outcome);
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
    public async Task The_owner_of_the_agency_hears_of_a_decision_on_a_project_that_still_applies()
    {
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Damascus", "دمشق");
        _agencies.Items[agency.Id] = agency;
        OffPlanProject suspended = NewProject();
        suspended.Suspend("سبب");
        OffPlanProject published = NewProject();
        _projects.Items.AddRange([suspended, published]);
        await _outbox.RecordAsync(suspended.Id, OwnerNoticeKind.ProjectSuspended, _timeProvider.GetUtcNow());
        await _outbox.RecordAsync(published.Id, OwnerNoticeKind.ProjectKeptSuspended, _timeProvider.GetUtcNow());
        await _outbox.RecordAsync(Guid.NewGuid(), OwnerNoticeKind.ProjectReinstated, _timeProvider.GetUtcNow());

        Assert.Equal(new OwnerNoticeRun(1, 0, 2, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal((agency.OwnerUserId, suspended.Id, OwnerNoticeKind.ProjectSuspended), Assert.Single(_notifier.Sent));

        OffPlanProject NewProject()
        {
            var project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "مشروع", null, "Damascus", "المزة", ConstructionStatus.Planned, 5, null, null, null, _timeProvider.GetUtcNow());
            project.Publish();
            return project;
        }
    }

    [Fact]
    public async Task A_notice_carries_the_name_and_the_reason_only_where_the_decision_needs_one()
    {
        MarketListing suspended = AddSuspended();
        MarketListing asked = AddAsked(Guid.NewGuid());
        Agency refused = AddAgency(verify: false);
        refused.Reject("الرقم غير صحيح");
        Agency agency = AddAgency(verify: true);
        AgencyPackage package = AddPackage(agency);
        PaymentOrder order = await AddOrderAsync(Guid.NewGuid(), PaymentOrderStatus.Rejected);
        foreach ((Guid subject, OwnerNoticeKind kind) in new[]
        {
            (suspended.Id, OwnerNoticeKind.ListingSuspended), (refused.Id, OwnerNoticeKind.AgencyRejected), (agency.Id, OwnerNoticeKind.AgencyVerified),
            (package.Id, OwnerNoticeKind.AgencyPackageAssigned), (order.Id, OwnerNoticeKind.PaymentRejected), (asked.Id, OwnerNoticeKind.ListingConfirmationRequested),
        })
        {
            await _outbox.RecordAsync(subject, kind, _timeProvider.GetUtcNow());
            _timeProvider.Advance(TimeSpan.FromSeconds(1));
        }

        await CreateSend().ExecuteAsync(10, MaximumAge);

        Assert.Equal(
            [
                new OwnerNoticeItem(suspended.Id, "Apartment", suspended.ModerationNote!),
                new OwnerNoticeItem(refused.Id, "مكتب الشام", "الرقم غير صحيح"),
                new OwnerNoticeItem(agency.Id, "مكتب الشام"),
                new OwnerNoticeItem(package.Id, "مكتب الشام", Until: package.ExpiresAt),
                new OwnerNoticeItem(order.ListingId, null, "لم يصل المبلغ"),
                new OwnerNoticeItem(asked.Id, "Apartment"),
            ],
            _notifier.Items);
        Assert.NotNull(suspended.ModerationNote);
    }

    [Fact]
    public async Task The_owner_of_a_stopped_account_hears_why_and_later_that_it_may_publish_again()
    {
        Guid owner = Guid.NewGuid();
        _stops.Stops[owner] = new PublishingStop(owner, _timeProvider.GetUtcNow(), "احتيال");
        await _outbox.RecordAsync(owner, OwnerNoticeKind.PublishingStopped, _timeProvider.GetUtcNow());
        Assert.Equal(new OwnerNoticeRun(1, 0, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
        Assert.Equal((owner, owner, OwnerNoticeKind.PublishingStopped), Assert.Single(_notifier.Sent));
        Assert.Equal("احتيال", Assert.Single(_notifier.Items).Reason);

        // Stopped again before the message went out: the account may not publish after all.
        await _outbox.RecordAsync(owner, OwnerNoticeKind.PublishingAllowed, _timeProvider.GetUtcNow());
        Assert.Equal(new OwnerNoticeRun(0, 0, 1, 0), await CreateSend().ExecuteAsync(10, MaximumAge));

        _stops.Stops.Clear();
        await _outbox.RecordAsync(owner, OwnerNoticeKind.PublishingAllowed, _timeProvider.GetUtcNow());
        Assert.Equal(new OwnerNoticeRun(1, 0, 0, 0), await CreateSend().ExecuteAsync(10, MaximumAge));
    }

    [Fact]
    public async Task Run_limits_must_be_positive()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateSend().ExecuteAsync(0, MaximumAge));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateSend().ExecuteAsync(1, TimeSpan.Zero));
    }

    private SendOwnerNoticesUseCase CreateSend() => new(_outbox, _listings, _agencies, _packages, _orders, _projects, _contractors, _stops, _reviews, _reviewEmails, _notifier, _timeProvider);

    [Theory]
    [InlineData(PaymentOrderStatus.Paid, OwnerNoticeKind.PaymentConfirmed)]
    [InlineData(PaymentOrderStatus.Rejected, OwnerNoticeKind.PaymentRejected)]
    public async Task Payers_are_told_and_sent_to_the_page_of_the_listing_they_paid_for(PaymentOrderStatus status, OwnerNoticeKind kind)
    {
        PaymentOrder order = await AddOrderAsync(Guid.NewGuid(), status);
        await _outbox.RecordAsync(order.Id, kind, _timeProvider.GetUtcNow());

        Assert.Equal(new OwnerNoticeRun(1, 0, 0, 0), await CreateSend().ExecuteAsync(10, TimeSpan.FromHours(72)));
        Assert.Equal((order.UserId, order.ListingId, kind), Assert.Single(_notifier.Sent));
    }

    [Fact]
    public async Task Payment_notices_that_do_not_match_or_have_no_payer_left_are_outdated()
    {
        PaymentOrder pending = await AddOrderAsync(Guid.NewGuid(), PaymentOrderStatus.Pending);
        PaymentOrder erased = await AddOrderAsync(Guid.Empty, PaymentOrderStatus.Paid);
        foreach (Guid orderId in new[] { pending.Id, erased.Id, Guid.NewGuid() })
            await _outbox.RecordAsync(orderId, OwnerNoticeKind.PaymentConfirmed, _timeProvider.GetUtcNow());

        Assert.Equal(new OwnerNoticeRun(0, 0, 3, 0), await CreateSend().ExecuteAsync(10, TimeSpan.FromHours(72)));
        Assert.Empty(_notifier.Sent);
    }

    private async Task<PaymentOrder> AddOrderAsync(Guid payerId, PaymentOrderStatus status)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var order = PaymentOrder.Restore(
            Guid.NewGuid(), payerId, PaymentProduct.FeaturedListing7Days, Guid.NewGuid(), new PaymentPrice(50000, "SYP"), PaymentMethod.BankTransfer, "BANK-1",
            now, status, status == PaymentOrderStatus.Rejected ? "لم يصل المبلغ" : null, status == PaymentOrderStatus.Pending ? null : now, null);
        await _orders.TryAddAsync(order);
        return order;
    }

    private Agency AddAgency(bool verify)
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب الشام", null, "Damascus", "دمشق");
        agency.RequestVerification("DM-1");
        if (verify)
            agency.Verify(_timeProvider.GetUtcNow());

        _agencies.Items[agency.Id] = agency;
        return agency;
    }

    private AgencyPackage AddPackage(Agency agency, int days = 30)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), agency.Id, 50, now.AddDays(days), null, now);
        _packages.Items[package.Id] = package;
        return package;
    }

    [Fact]
    public async Task Reviews_that_came_close_together_are_one_message_about_those_that_visitors_see()
    {
        Guid owner = Guid.NewGuid(), stopped = Guid.NewGuid();
        Agency agency = Agency.Create(Guid.NewGuid(), owner, "مكتب النور", null, "Aleppo", "حلب");
        _agencies.Items[agency.Id] = agency;
        Contractor draft = Contractor.Create(Guid.NewGuid(), owner, "ورشة", null, "Aleppo", null, ContractorSpecialty.Painting, "+963912345678", _timeProvider.GetUtcNow());
        await _contractors.TryAddAsync(draft);
        _stops.Stops[stopped] = new PublishingStop(stopped, _timeProvider.GetUtcNow(), "احتيال");

        await ReviewAsync(agency.Id, 1);
        await ReviewAsync(agency.Id, 5);
        (await ReviewAsync(agency.Id, 2)).SetReply("شكراً", _timeProvider.GetUtcNow());
        await ReviewAsync(agency.Id, 3, stopped);
        _reviews.Items.Remove(await ReviewAsync(agency.Id, 4));
        await ReviewAsync(draft.Id, 4, type: ReviewSubjectType.Contractor);

        OwnerNoticeRun run = await CreateSend().ExecuteAsync(100, MaximumAge);

        Assert.Equal(new OwnerNoticeRun(1, 0, 4, 0), run);
        Assert.Equal((owner, agency.Id, OwnerNoticeKind.AgencyReviewed), Assert.Single(_notifier.Sent));
        Assert.Equal([("مكتب النور", 1), ("مكتب النور", 5)], _notifier.Items.Select(item => (item.Name, item.Rating ?? 0)));

        async Task<Review> ReviewAsync(Guid subject, int rating, Guid? author = null, ReviewSubjectType type = ReviewSubjectType.Agency)
        {
            _timeProvider.Advance(TimeSpan.FromMinutes(1));
            Review review = Review.Create(Guid.NewGuid(), author ?? Guid.NewGuid(), subject, type, rating, null, _timeProvider.GetUtcNow());
            await _reviews.TryAddAsync(review);
            await _outbox.RecordAsync(review.Id, type == ReviewSubjectType.Agency ? OwnerNoticeKind.AgencyReviewed : OwnerNoticeKind.ContractorReviewed, review.CreatedAt);
            return review;
        }
    }

    [Fact]
    public async Task Whoever_turned_emails_about_reviews_off_gets_only_the_others()
    {
        Agency agency = AddAgency(verify: true);
        _reviewEmails.Stopped.Add(agency.OwnerUserId);
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), agency.Id, ReviewSubjectType.Agency, 1, null, _timeProvider.GetUtcNow());
        await _reviews.TryAddAsync(review);
        await _outbox.RecordAsync(review.Id, OwnerNoticeKind.AgencyReviewed, review.CreatedAt);
        await _outbox.RecordAsync(agency.Id, OwnerNoticeKind.AgencyVerified, review.CreatedAt);

        Assert.Equal(new OwnerNoticeRun(1, 0, 1, 0), await CreateSend().ExecuteAsync(100, MaximumAge));
        Assert.Equal(OwnerNoticeKind.AgencyVerified, Assert.Single(_notifier.Sent).Item3);
    }

    private Task Record(MarketListing listing, OwnerNoticeKind kind) => _outbox.RecordAsync(listing.Id, kind, _timeProvider.GetUtcNow());

    private MarketListing AddAsked(Guid publisherUserId)
    {
        MarketListing listing = CreateReadyDraft(publisherUserId);
        listing.Publish(_timeProvider.GetUtcNow());
        listing.RequestConfirmation(_timeProvider.GetUtcNow());
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private MarketListing AddSuspended(Guid? publisherUserId = null)
    {
        MarketListing listing = CreateReadyDraft(publisherUserId);
        listing.Publish();
        listing.Suspend("صور مضللة");
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private MarketListing AddExpired()
    {
        MarketListing listing = CreateReadyDraft();
        listing.Publish(_timeProvider.GetUtcNow());
        listing.Expire(_timeProvider.GetUtcNow());
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private MarketListing AddAsked()
    {
        MarketListing listing = CreateReadyDraft();
        listing.Publish(_timeProvider.GetUtcNow());
        listing.RequestConfirmation(_timeProvider.GetUtcNow());
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private static MarketListing ListingIn(string state)
    {
        MarketListing listing = CreateReadyDraft();
        DateTimeOffset at = DateTimeOffset.UnixEpoch;

        if (state is "pending" or "rejected")
            listing.SubmitForReview(at);
        else if (state != "draft")
            listing.Publish(at);

        switch (state)
        {
            case "draft" or "pending" or "published":
                break;
            case "rejected":
                listing.Reject("الصور لعقار آخر");
                break;
            case "paused":
                listing.Pause();
                break;
            case "expired":
                listing.Expire(at);
                break;
            case "paused after resuming":
                listing.Expire(at);
                listing.Resume(at);
                listing.Pause();
                break;
            case "asked":
                listing.RequestConfirmation(at);
                break;
            case "confirmed after asking":
                listing.RequestConfirmation(at);
                listing.ConfirmAvailable(at);
                break;
            case "suspended":
                listing.Suspend("صور مضللة");
                break;
            case "closed":
                listing.Close(ListingClosureReason.Sold);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }

        return listing;
    }

    private MarketListing AddRejected()
    {
        MarketListing listing = CreateReadyDraft();
        listing.SubmitForReview(_timeProvider.GetUtcNow());
        listing.Reject("الصور لعقار آخر");
        _listings.Items[listing.Id] = listing;
        return listing;
    }

    private static MarketListing CreateReadyDraft(Guid? publisherUserId = null)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            publisherUserId ?? Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        return listing;
    }

    private sealed class EndingPackages : IEndingPackageQuery
    {
        public List<Guid> Found { get; } = [];

        public (DateTimeOffset Now, DateTimeOffset EndingBefore, DateTimeOffset AssignedBefore, int Take) Asked { get; private set; }

        public Task<IReadOnlyList<Guid>> ListUnannouncedAsync(
            DateTimeOffset now, DateTimeOffset endingBefore, DateTimeOffset assignedBefore, int take, CancellationToken cancellationToken = default)
        {
            Asked = (now, endingBefore, assignedBefore, take);
            return Task.FromResult<IReadOnlyList<Guid>>(Found);
        }
    }

    private sealed class ReviewEmails : IReviewEmailStore
    {
        public HashSet<Guid> Stopped { get; } = [];

        public Task<bool> AreStoppedAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stopped.Contains(userId));

        public Task SetStoppedAsync(Guid userId, bool stopped, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class RecordingNotifier : IOwnerNoticeNotifier
    {
        public List<(Guid OwnerUserId, Guid SubjectId, OwnerNoticeKind Kind)> Sent { get; } = [];

        public MessageDelivery Delivery { get; set; } = MessageDelivery.Sent;

        public int Tries { get; private set; }

        public Action<Guid>? OnNotify { get; set; }

        public List<int> Counts { get; } = [];

        public List<OwnerNoticeItem> Items { get; } = [];

        public Task<MessageDelivery> NotifyAsync(Guid ownerUserId, OwnerNoticeKind kind, IReadOnlyList<OwnerNoticeItem> items, CancellationToken cancellationToken = default)
        {
            Guid subjectId = items[0].PageId;
            OnNotify?.Invoke(subjectId);
            Tries++;
            if (Delivery == MessageDelivery.Sent)
            {
                Sent.Add((ownerUserId, subjectId, kind));
                Counts.Add(items.Count);
                Items.AddRange(items);
            }

            return Task.FromResult(Delivery);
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

    /// <summary>Agencies by id; only lookups by id are used by the worker.</summary>
    private sealed class Agencies : IAgencyRepository
    {
        public Dictionary<Guid, Agency> Items { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>Packages by id; only lookups by id are used by the worker.</summary>
    private sealed class Packages : IAgencyPackageRepository
    {
        public Dictionary<Guid, AgencyPackage> Items { get; } = [];

        public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(packageId));

        public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.Where(package => package.AgencyId == agencyId && package.IsActive(now)).MaxBy(package => package.ExpiresAt));

        public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TryAddAsync(AgencyPackage package, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
