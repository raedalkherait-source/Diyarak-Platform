using Diyarak.Platform.Listing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingAggregateTests
{
    private static MarketListing CreateDraft()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("شقة للبيع"));
        listing.SetPrice(ListingPrice.OnRequest());
        return listing;
    }

    private static MarketListing CreatePublished()
    {
        MarketListing listing = CreateDraft();
        listing.Publish();
        return listing;
    }

    [Fact]
    public void InitialVersion_is_1() => Assert.Equal(1, MarketListing.InitialVersion);

    [Fact]
    public void MaximumModerationNoteLength_is_500() => Assert.Equal(500, MarketListing.MaximumModerationNoteLength);

    [Fact]
    public void Publish_records_published_at_timestamp()
    {
        MarketListing listing = CreateDraft();
        DateTimeOffset at = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

        listing.Publish(at);

        Assert.Equal(at, listing.PublishedAt);
    }

    [Fact]
    public void Publish_without_timestamp_sets_null_published_at()
    {
        MarketListing listing = CreateDraft();
        listing.Publish();

        Assert.Null(listing.PublishedAt);
    }

    [Fact]
    public void Draft_is_editable_but_not_publicly_visible()
    {
        MarketListing listing = CreateDraft();
        Assert.True(listing.IsEditable);
        Assert.False(listing.IsPubliclyVisible);
    }

    [Fact]
    public void Published_is_editable_and_publicly_visible()
    {
        MarketListing listing = CreatePublished();
        Assert.True(listing.IsEditable);
        Assert.True(listing.IsPubliclyVisible);
    }

    [Fact]
    public void Suspended_is_editable_but_not_publicly_visible()
    {
        MarketListing listing = CreatePublished();
        listing.Suspend("ملاحظة");
        Assert.True(listing.IsEditable);
        Assert.False(listing.IsPubliclyVisible);
    }

    [Fact]
    public void Suspend_from_paused_state()
    {
        MarketListing listing = CreatePublished();
        listing.Pause();

        listing.Suspend("مخالفة");

        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.Equal("مخالفة", listing.ModerationNote);
    }

    [Fact]
    public void SetContext_rejects_null()
    {
        MarketListing listing = CreateDraft();
        Assert.Throws<ArgumentNullException>(() => listing.SetContext(null!));
    }

    [Fact]
    public void SetHeadline_rejects_null()
    {
        MarketListing listing = CreateDraft();
        Assert.Throws<ArgumentNullException>(() => listing.SetHeadline(null!));
    }

    [Fact]
    public void SetPrice_rejects_null()
    {
        MarketListing listing = CreateDraft();
        Assert.Throws<ArgumentNullException>(() => listing.SetPrice(null!));
    }

    [Fact]
    public void SetContact_rejects_null()
    {
        MarketListing listing = CreateDraft();
        Assert.Throws<ArgumentNullException>(() => listing.SetContact(null!));
    }

    [Fact]
    public void Editing_while_suspended_is_allowed()
    {
        MarketListing listing = CreatePublished();
        listing.Suspend("review");

        listing.SetHeadline(new ListingHeadline("عنوان محدث"));
        Assert.Equal("عنوان محدث", listing.Headline!.Value);
    }

    [Fact]
    public void Editing_while_paused_is_allowed()
    {
        MarketListing listing = CreatePublished();
        listing.Pause();

        listing.SetPrice(ListingPrice.OnRequest());
        Assert.NotNull(listing.Price);
    }

    [Fact]
    public void Close_clears_moderation_note()
    {
        MarketListing listing = CreatePublished();
        listing.Suspend("ملاحظة مشرف");

        listing.Close(ListingClosureReason.Withdrawn);

        Assert.Null(listing.ModerationNote);
    }

    [Fact]
    public void Reinstate_cannot_be_called_on_non_suspended()
    {
        MarketListing listing = CreatePublished();
        Assert.Throws<InvalidOperationException>(() => listing.Reinstate());

        listing.Pause();
        Assert.Throws<InvalidOperationException>(() => listing.Reinstate());
    }

    [Fact]
    public void Suspend_rejects_draft_and_closed()
    {
        MarketListing draft = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        Assert.Throws<InvalidOperationException>(() => draft.Suspend("note"));

        MarketListing closed = CreatePublished();
        closed.Close(ListingClosureReason.Sold);
        Assert.Throws<InvalidOperationException>(() => closed.Suspend("note"));
    }

    [Fact]
    public void Restore_rejects_zero_version()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketListing.Restore(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property),
                version: 0));
    }

    [Fact]
    public void Restore_rejects_negative_version()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketListing.Restore(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property),
                version: -1));
    }
}
