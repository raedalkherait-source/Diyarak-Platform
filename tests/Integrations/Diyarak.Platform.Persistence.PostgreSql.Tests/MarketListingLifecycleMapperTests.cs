using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class MarketListingLifecycleMapperTests
{
    [Fact]
    public void Paused_listing_round_trips()
    {
        MarketListing listing = CreatePublished();
        listing.Pause();

        MarketListing restored = MarketListingRecordMapper.ToDomain(MarketListingRecordMapper.FromDomain(listing));

        Assert.Equal(ListingStatus.Paused, restored.Status);
        Assert.Null(restored.ClosureReason);
    }

    [Fact]
    public void Closed_listing_round_trips_with_reason_and_time()
    {
        var closedAt = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        MarketListing listing = CreatePublished();
        listing.Close(ListingClosureReason.Sold, closedAt);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(((int?)ListingClosureReason.Sold, (DateTimeOffset?)closedAt), (record.ClosureReason, record.ClosedAt));
        Assert.Equal((ListingStatus.Closed, (ListingClosureReason?)ListingClosureReason.Sold, (DateTimeOffset?)closedAt), (restored.Status, restored.ClosureReason, restored.ClosedAt));
    }

    [Fact]
    public void A_listing_closed_before_the_time_was_recorded_round_trips_without_one()
    {
        // Suspended listings could be closed as sold then, and must still load.
        MarketListing listing = CreatePublished();
        listing.Close(ListingClosureReason.Sold);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Null(record.ClosedAt);
        Assert.Equal((ListingStatus.Closed, (ListingClosureReason?)ListingClosureReason.Sold, (DateTimeOffset?)null), (restored.Status, restored.ClosureReason, restored.ClosedAt));
    }

    [Fact]
    public void Inconsistent_closure_data_is_rejected()
    {
        MarketListing closed = CreatePublished();
        closed.Close(ListingClosureReason.Rented);
        MarketListingRecord missingReason = MarketListingRecordMapper.FromDomain(closed);
        missingReason.ClosureReason = null;

        MarketListingRecord unexpectedReason = MarketListingRecordMapper.FromDomain(CreatePublished());
        unexpectedReason.ClosureReason = (int)ListingClosureReason.Sold;

        MarketListingRecord unexpectedTime = MarketListingRecordMapper.FromDomain(CreatePublished());
        unexpectedTime.ClosedAt = DateTimeOffset.UtcNow;

        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(missingReason));
        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(unexpectedReason));
        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(unexpectedTime));
    }

    [Fact]
    public void Publication_time_round_trips_and_drafts_cannot_carry_one()
    {
        var publishedAt = new DateTimeOffset(2026, 11, 21, 8, 30, 0, TimeSpan.Zero);
        MarketListing listing = CreatePublished(publishedAt);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(publishedAt, record.FirstPublishedAt);
        Assert.Equal(publishedAt, restored.PublishedAt);

        record.Status = (int)ListingStatus.Draft;
        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void A_listing_waiting_for_review_round_trips_with_its_submission_time()
    {
        var submittedAt = new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
        MarketListing listing = CreateReadyDraft();
        listing.SubmitForReview(submittedAt);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(((int)ListingStatus.PendingReview, submittedAt, (DateTimeOffset?)null), (record.Status, record.ReviewRequestedAt, record.FirstPublishedAt));
        Assert.Equal((ListingStatus.PendingReview, submittedAt, (DateTimeOffset?)null), (restored.Status, restored.ReviewRequestedAt, restored.PublishedAt));
    }

    [Fact]
    public void A_rejected_draft_round_trips_with_its_note()
    {
        MarketListing listing = CreateReadyDraft();
        listing.SubmitForReview(DateTimeOffset.UtcNow);
        listing.Reject("الصور لعقار آخر");

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(((int)ListingStatus.Draft, "الصور لعقار آخر", (DateTimeOffset?)null), (record.Status, record.ModerationNote, record.ReviewRequestedAt));
        Assert.Equal((ListingStatus.Draft, "الصور لعقار آخر", (DateTimeOffset?)null, (DateTimeOffset?)null), (restored.Status, restored.ModerationNote, restored.ReviewRequestedAt, restored.PublishedAt));
    }

    [Fact]
    public void Inconsistent_review_data_is_rejected()
    {
        MarketListing pending = CreateReadyDraft();
        pending.SubmitForReview(DateTimeOffset.UtcNow);

        MarketListingRecord withoutTime = MarketListingRecordMapper.FromDomain(pending);
        withoutTime.ReviewRequestedAt = null;
        MarketListingRecord withNote = MarketListingRecordMapper.FromDomain(pending);
        withNote.ModerationNote = "x";
        MarketListingRecord withPublication = MarketListingRecordMapper.FromDomain(pending);
        withPublication.FirstPublishedAt = DateTimeOffset.UtcNow;
        MarketListingRecord draftWithRequest = MarketListingRecordMapper.FromDomain(CreateReadyDraft());
        draftWithRequest.ReviewRequestedAt = DateTimeOffset.UtcNow;
        MarketListingRecord rejectedWithRequest = MarketListingRecordMapper.FromDomain(CreateReadyDraft());
        (rejectedWithRequest.ModerationNote, rejectedWithRequest.ReviewRequestedAt) = ("x", DateTimeOffset.UtcNow);
        MarketListingRecord pausedWithNote = MarketListingRecordMapper.FromDomain(CreatePublished());
        pausedWithNote.ModerationNote = "x";

        foreach (MarketListingRecord record in new[] { withoutTime, withNote, withPublication, draftWithRequest, rejectedWithRequest, pausedWithNote })
            Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(record));
    }

    [Fact]
    public void A_confirmation_round_trips_through_every_later_status()
    {
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset confirmedAt = publishedAt.AddDays(30);
        MarketListing published = CreatePublished(publishedAt);
        published.ConfirmAvailable(confirmedAt);
        MarketListing suspended = CreatePublished(publishedAt);
        suspended.ConfirmAvailable(confirmedAt);
        suspended.Suspend("صور مضللة");
        MarketListing closed = CreatePublished(publishedAt);
        closed.ConfirmAvailable(confirmedAt);
        closed.Close(ListingClosureReason.Sold);

        foreach (MarketListing listing in new[] { published, suspended, closed })
        {
            MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
            MarketListing restored = MarketListingRecordMapper.ToDomain(record);

            Assert.Equal((confirmedAt, (DateTimeOffset?)null), (record.ConfirmedAt, record.ExpiredAt));
            Assert.Equal((listing.Status, (DateTimeOffset?)confirmedAt, (DateTimeOffset?)publishedAt), (restored.Status, restored.ConfirmedAt, restored.PublishedAt));
        }
    }

    [Fact]
    public void An_expired_listing_round_trips_as_paused_with_its_expiry()
    {
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset expiredAt = publishedAt.AddDays(61);
        MarketListing expired = CreatePublished(publishedAt);
        expired.Expire(expiredAt);
        MarketListing paused = CreatePublished(publishedAt);
        paused.Pause();

        MarketListingRecord expiredRecord = MarketListingRecordMapper.FromDomain(expired);
        MarketListing restoredExpired = MarketListingRecordMapper.ToDomain(expiredRecord);
        MarketListing restoredPaused = MarketListingRecordMapper.ToDomain(MarketListingRecordMapper.FromDomain(paused));

        Assert.Equal(((int)ListingStatus.Paused, (DateTimeOffset?)expiredAt, (DateTimeOffset?)publishedAt), (expiredRecord.Status, expiredRecord.ExpiredAt, expiredRecord.ConfirmedAt));
        Assert.Equal((ListingStatus.Paused, (DateTimeOffset?)expiredAt, (DateTimeOffset?)publishedAt), (restoredExpired.Status, restoredExpired.ExpiredAt, restoredExpired.ConfirmedAt));
        Assert.Equal((ListingStatus.Paused, (DateTimeOffset?)null), (restoredPaused.Status, restoredPaused.ExpiredAt));
    }

    [Fact]
    public void A_request_to_confirm_round_trips_with_the_published_listing()
    {
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset requestedAt = publishedAt.AddDays(53);
        MarketListing asked = CreatePublished(publishedAt);
        asked.RequestConfirmation(requestedAt);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(asked);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal(requestedAt, record.ConfirmationRequestedAt);
        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)requestedAt, (DateTimeOffset?)publishedAt), (restored.Status, restored.ConfirmationRequestedAt, restored.ConfirmedAt));
        Assert.Null(MarketListingRecordMapper.FromDomain(CreatePublished(publishedAt)).ConfirmationRequestedAt);
    }

    [Fact]
    public void Inconsistent_confirmation_or_expiry_data_is_rejected()
    {
        MarketListingRecord draftWithConfirmation = MarketListingRecordMapper.FromDomain(CreateReadyDraft());
        draftWithConfirmation.ConfirmedAt = DateTimeOffset.UtcNow;
        MarketListing pending = CreateReadyDraft();
        pending.SubmitForReview(DateTimeOffset.UtcNow);
        MarketListingRecord pendingWithConfirmation = MarketListingRecordMapper.FromDomain(pending);
        pendingWithConfirmation.ConfirmedAt = DateTimeOffset.UtcNow;
        MarketListingRecord publishedWithExpiry = MarketListingRecordMapper.FromDomain(CreatePublished(DateTimeOffset.UtcNow));
        publishedWithExpiry.ExpiredAt = DateTimeOffset.UtcNow;
        MarketListing closed = CreatePublished(DateTimeOffset.UtcNow);
        closed.Close(ListingClosureReason.Sold);
        MarketListingRecord closedWithExpiry = MarketListingRecordMapper.FromDomain(closed);
        closedWithExpiry.ExpiredAt = DateTimeOffset.UtcNow;
        MarketListing paused = CreatePublished(DateTimeOffset.UtcNow);
        paused.Pause();
        MarketListingRecord pausedWithRequest = MarketListingRecordMapper.FromDomain(paused);
        pausedWithRequest.ConfirmationRequestedAt = DateTimeOffset.UtcNow;
        MarketListingRecord draftWithRequest = MarketListingRecordMapper.FromDomain(CreateReadyDraft());
        draftWithRequest.ConfirmationRequestedAt = DateTimeOffset.UtcNow;

        foreach (MarketListingRecord record in new[] { draftWithConfirmation, pendingWithConfirmation, publishedWithExpiry, closedWithExpiry, pausedWithRequest, draftWithRequest })
            Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(record));
    }

    private static MarketListing CreatePublished(DateTimeOffset? publishedAt = null)
    {
        MarketListing listing = CreateReadyDraft();
        listing.Publish(publishedAt);
        return listing;
    }

    private static MarketListing CreateReadyDraft()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        return listing;
    }
}
