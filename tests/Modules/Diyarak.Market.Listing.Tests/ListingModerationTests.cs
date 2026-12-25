using Diyarak.Platform.Listing;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingModerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Suspension_hides_listing_and_blocks_owner_resume_until_reinstated()
    {
        Listing listing = CreatePublished();

        listing.Suspend("  صور مضللة  ");

        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.Equal("صور مضللة", listing.ModerationNote);
        Assert.False(listing.IsPubliclyVisible);
        Assert.True(listing.IsEditable);
        Assert.Throws<InvalidOperationException>(() => listing.Resume());
        Assert.Throws<InvalidOperationException>(listing.Pause);

        listing.Reinstate();

        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Null(listing.ModerationNote);
    }

    [Fact]
    public void Review_request_keeps_its_first_time_until_a_moderator_answers()
    {
        Listing listing = CreatePublished();
        Assert.Throws<InvalidOperationException>(() => listing.RequestReview(Now));
        listing.Suspend("صور مضللة");

        listing.RequestReview(Now);
        listing.RequestReview(Now.AddDays(1));

        Assert.Equal(Now, listing.ReviewRequestedAt);

        listing.KeepSuspended("  الصورة الثانية ما زالت لعقار آخر  ");

        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.Equal("الصورة الثانية ما زالت لعقار آخر", listing.ModerationNote);
        Assert.Null(listing.ReviewRequestedAt);

        listing.RequestReview(Now.AddDays(2));
        listing.Reinstate();

        Assert.Null(listing.ReviewRequestedAt);
        Assert.Throws<InvalidOperationException>(() => listing.KeepSuspended("x"));
    }

    [Fact]
    public void Keeping_suspended_requires_a_valid_note()
    {
        Listing listing = CreatePublished();
        listing.Suspend("Duplicate");

        Assert.Throws<ArgumentException>(() => listing.KeepSuspended(" "));
        Assert.Throws<ArgumentException>(() => listing.KeepSuspended(new string('x', Listing.MaximumModerationNoteLength + 1)));
        Assert.Equal("Duplicate", listing.ModerationNote);
    }

    [Fact]
    public void Closing_or_suspending_again_clears_a_review_request()
    {
        Listing closed = CreatePublished();
        closed.Suspend("Duplicate");
        closed.RequestReview(Now);
        closed.Close(ListingClosureReason.Withdrawn);
        Assert.Null(closed.ReviewRequestedAt);

        Listing resuspended = CreatePublished();
        resuspended.Suspend("Duplicate");
        resuspended.RequestReview(Now);
        resuspended.Reinstate();
        resuspended.Suspend("احتيال");
        Assert.Null(resuspended.ReviewRequestedAt);
    }

    [Fact]
    public void Suspended_listing_can_be_withdrawn_by_owner()
    {
        Listing listing = CreatePublished();
        listing.Suspend("Duplicate");

        listing.Close(ListingClosureReason.Withdrawn);

        Assert.Equal(ListingStatus.Closed, listing.Status);
        Assert.Null(listing.ModerationNote);
    }

    [Theory]
    [InlineData(ListingClosureReason.Sold)]
    [InlineData(ListingClosureReason.Rented)]
    public void Suspended_listing_cannot_be_closed_as_sold_or_rented(ListingClosureReason reason)
    {
        Listing listing = CreatePublished();
        listing.Suspend("Duplicate");

        Assert.Throws<InvalidOperationException>(() => listing.Close(reason, Now));

        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.Equal("Duplicate", listing.ModerationNote);
        Assert.Null(listing.ClosureReason);
    }

    [Fact]
    public void Suspension_requires_note_and_suspendable_status()
    {
        Listing listing = CreatePublished();
        Assert.Throws<ArgumentException>(() => listing.Suspend(" "));
        Assert.Throws<ArgumentException>(() => listing.Suspend(new string('x', Listing.MaximumModerationNoteLength + 1)));

        Listing draft = CreatePublished();
        draft.Close(ListingClosureReason.Sold);
        Assert.Throws<InvalidOperationException>(() => draft.Suspend("x"));
        Assert.Throws<InvalidOperationException>(() => CreatePublished().Reinstate());
    }

    [Fact]
    public void Report_trims_comment_and_resolves_once()
    {
        Guid listingId = Guid.NewGuid();
        var report = new ListingReport(Guid.NewGuid(), listingId, ListingReportReason.FraudOrScam, "  طلب دفعة مقدمة  ", Now);

        Assert.True(report.IsOpen);
        Assert.Equal("طلب دفعة مقدمة", report.Comment);

        Guid moderator = Guid.NewGuid();
        report.Resolve(ListingReportResolution.ListingSuspended, moderator, Now.AddHours(1));

        Assert.False(report.IsOpen);
        Assert.Equal(moderator, report.ResolvedByUserId);
        Assert.Throws<InvalidOperationException>(() => report.Resolve(ListingReportResolution.Dismissed, moderator, Now));
    }

    [Fact]
    public void Report_validates_input()
    {
        Assert.Null(new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, "   ", Now).Comment);
        Assert.Throws<ArgumentException>(() => new ListingReport(Guid.NewGuid(), Guid.Empty, ListingReportReason.Other, null, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ListingReport(Guid.NewGuid(), Guid.NewGuid(), (ListingReportReason)99, null, Now));
        Assert.Throws<ArgumentException>(() => new ListingReport(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, new string('x', 501), Now));
        Assert.Throws<ArgumentException>(() => ListingReport.Restore(Guid.NewGuid(), Guid.NewGuid(), ListingReportReason.Other, null, Now, ListingReportResolution.Dismissed, null, null));
    }

    [Fact]
    public void Review_before_publication_keeps_the_listing_hidden_until_a_moderator_approves_it()
    {
        Listing listing = CreateReadyDraft();

        listing.SubmitForReview(Now);

        Assert.Equal(ListingStatus.PendingReview, listing.Status);
        Assert.Equal(Now, listing.ReviewRequestedAt);
        Assert.Null(listing.PublishedAt);
        Assert.False(listing.IsPubliclyVisible);
        Assert.True(listing.IsEditable);
        Assert.Throws<InvalidOperationException>(() => listing.Publish(Now));
        Assert.Throws<InvalidOperationException>(() => listing.SubmitForReview(Now));
        Assert.Throws<InvalidOperationException>(listing.Pause);
        Assert.Throws<InvalidOperationException>(() => listing.Suspend("x"));
        Assert.Throws<InvalidOperationException>(() => listing.Close(ListingClosureReason.Withdrawn));

        // Asking again for a suspended listing's review does not apply to a listing waiting for approval.
        Assert.Throws<InvalidOperationException>(() => listing.RequestReview(Now.AddHours(1)));

        listing.Approve(Now.AddHours(2));

        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Equal(Now.AddHours(2), listing.PublishedAt);
        Assert.Null(listing.ReviewRequestedAt);
        Assert.True(listing.IsPubliclyVisible);
        Assert.Throws<InvalidOperationException>(() => listing.Approve(Now));
        Assert.Throws<InvalidOperationException>(() => listing.Reject("x"));
    }

    [Fact]
    public void Rejection_returns_the_listing_to_draft_with_a_note_until_it_is_sent_again()
    {
        Listing listing = CreateReadyDraft();
        listing.SubmitForReview(Now);

        Assert.Throws<ArgumentException>(() => listing.Reject("   "));
        Assert.Throws<ArgumentException>(() => listing.Reject(new string('x', Listing.MaximumModerationNoteLength + 1)));
        Assert.Equal(ListingStatus.PendingReview, listing.Status);

        listing.Reject("  الصور لعقار آخر  ");

        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Equal("الصور لعقار آخر", listing.ModerationNote);
        Assert.Null(listing.ReviewRequestedAt);
        Assert.Null(listing.PublishedAt);

        listing.SetHeadline(new ListingHeadline("Apartment with its own photos"));
        listing.SubmitForReview(Now.AddDays(1));

        Assert.Null(listing.ModerationNote);
        Assert.Equal(Now.AddDays(1), listing.ReviewRequestedAt);
    }

    [Fact]
    public void Publishing_a_rejected_draft_directly_clears_the_note()
    {
        // Review can be turned off while a rejected draft waits for its publisher.
        Listing listing = CreateReadyDraft();
        listing.SubmitForReview(Now);
        listing.Reject("الصور لعقار آخر");

        listing.Publish(Now.AddDays(1));

        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Null(listing.ModerationNote);
    }

    [Fact]
    public void Only_a_ready_draft_can_be_sent_for_review()
    {
        var listing = new Listing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));

        Assert.Throws<InvalidOperationException>(() => listing.SubmitForReview(Now));
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Throws<InvalidOperationException>(() => CreatePublished().SubmitForReview(Now));
    }

    [Fact]
    public void A_publisher_can_withdraw_a_listing_from_review_and_send_it_again()
    {
        Listing listing = CreateReadyDraft();
        listing.SubmitForReview(Now);

        listing.WithdrawFromReview();

        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Null(listing.ReviewRequestedAt);
        Assert.Null(listing.ModerationNote);
        Assert.Null(listing.PublishedAt);
        Assert.Throws<InvalidOperationException>(() => listing.Approve(Now));
        Assert.Throws<InvalidOperationException>(() => listing.Reject("x"));

        listing.SubmitForReview(Now.AddDays(1));

        Assert.Equal(ListingStatus.PendingReview, listing.Status);
        Assert.Equal(Now.AddDays(1), listing.ReviewRequestedAt);
    }

    [Fact]
    public void Only_a_listing_waiting_for_review_can_be_withdrawn_from_review()
    {
        Listing draft = CreateReadyDraft();
        Assert.Throws<InvalidOperationException>(draft.WithdrawFromReview);
        Assert.Equal(ListingStatus.Draft, draft.Status);

        Listing published = CreatePublished();
        Assert.Throws<InvalidOperationException>(published.WithdrawFromReview);
        Assert.Equal(ListingStatus.Published, published.Status);

        Listing rejected = CreateReadyDraft();
        rejected.SubmitForReview(Now);
        rejected.Reject("الصور لعقار آخر");
        Assert.Throws<InvalidOperationException>(rejected.WithdrawFromReview);
        Assert.Equal("الصور لعقار آخر", rejected.ModerationNote);
    }

    private static Listing CreatePublished()
    {
        Listing listing = CreateReadyDraft();
        listing.Publish();
        return listing;
    }

    private static Listing CreateReadyDraft()
    {
        var listing = new Listing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        return listing;
    }
}
