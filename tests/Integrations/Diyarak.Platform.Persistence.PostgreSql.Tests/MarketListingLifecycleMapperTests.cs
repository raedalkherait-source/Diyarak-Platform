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
    public void Closed_listing_round_trips_with_reason()
    {
        MarketListing listing = CreatePublished();
        listing.Close(ListingClosureReason.Sold);

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        MarketListing restored = MarketListingRecordMapper.ToDomain(record);

        Assert.Equal((int)ListingClosureReason.Sold, record.ClosureReason);
        Assert.Equal(ListingStatus.Closed, restored.Status);
        Assert.Equal(ListingClosureReason.Sold, restored.ClosureReason);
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

        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(missingReason));
        Assert.Throws<InvalidOperationException>(() => MarketListingRecordMapper.ToDomain(unexpectedReason));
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
