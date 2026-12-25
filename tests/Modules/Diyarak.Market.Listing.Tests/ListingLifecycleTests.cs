using Diyarak.Platform.Listing;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Published_listing_can_be_paused_resumed_and_closed()
    {
        Listing listing = CreatePublished();

        listing.Pause();
        Assert.Equal(ListingStatus.Paused, listing.Status);
        Assert.False(listing.IsPubliclyVisible);
        Assert.True(listing.IsEditable);

        listing.SetPrice(ListingPrice.OnRequest());

        listing.Resume();
        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.True(listing.IsPubliclyVisible);

        listing.Close(ListingClosureReason.Sold);
        Assert.Equal(ListingStatus.Closed, listing.Status);
        Assert.Equal(ListingClosureReason.Sold, listing.ClosureReason);
        Assert.False(listing.IsEditable);
        Assert.False(listing.IsPubliclyVisible);
    }

    [Fact]
    public void Paused_listing_can_be_closed_directly()
    {
        Listing listing = CreatePublished();
        listing.Pause();

        listing.Close(ListingClosureReason.Withdrawn);

        Assert.Equal(ListingStatus.Closed, listing.Status);
    }

    [Fact]
    public void Invalid_transitions_are_rejected()
    {
        Listing draft = CreateDraft();
        Assert.Throws<InvalidOperationException>(draft.Pause);
        Assert.Throws<InvalidOperationException>(() => draft.Resume());
        Assert.Throws<InvalidOperationException>(() => draft.Close(ListingClosureReason.Withdrawn));

        Listing published = CreatePublished();
        Assert.Throws<InvalidOperationException>(() => published.Resume());
        Assert.Throws<InvalidOperationException>(() => published.Publish());

        published.Close(ListingClosureReason.Rented);
        Assert.Throws<InvalidOperationException>(published.Pause);
        Assert.Throws<InvalidOperationException>(() => published.Resume());
        Assert.Throws<InvalidOperationException>(() => published.Close(ListingClosureReason.Sold));
        Assert.Equal(ListingClosureReason.Rented, published.ClosureReason);
    }

    [Fact]
    public void Close_rejects_undefined_reason()
    {
        Listing listing = CreatePublished();

        Assert.Throws<ArgumentOutOfRangeException>(() => listing.Close((ListingClosureReason)42));
        Assert.Equal(ListingStatus.Published, listing.Status);
    }

    [Theory]
    [InlineData(ListingClosureReason.Sold)]
    [InlineData(ListingClosureReason.Rented)]
    public void Everyone_may_see_for_90_days_that_a_listing_was_sold_or_rented(ListingClosureReason reason)
    {
        Listing listing = CreatePublished();
        Assert.False(listing.IsClosurePublicAt(Now));

        listing.Close(reason, Now);

        Assert.Equal(Now, listing.ClosedAt);
        Assert.Equal(Now.AddDays(90), listing.ClosurePublicUntil);
        Assert.True(listing.IsClosurePublicAt(Now));
        Assert.True(listing.IsClosurePublicAt(Now.AddDays(90).AddTicks(-1)));
        Assert.False(listing.IsClosurePublicAt(Now.AddDays(90)));
        Assert.False(listing.IsPubliclyVisible);
    }

    [Fact]
    public void Nobody_sees_that_a_listing_was_withdrawn_or_closed_before_the_time_was_recorded()
    {
        Listing withdrawn = CreatePublished();
        withdrawn.Close(ListingClosureReason.Withdrawn, Now);
        Assert.Equal(Now, withdrawn.ClosedAt);
        Assert.Null(withdrawn.ClosurePublicUntil);
        Assert.False(withdrawn.IsClosurePublicAt(Now));

        Listing older = CreatePublished();
        older.Close(ListingClosureReason.Sold);
        Assert.Null(older.ClosedAt);
        Assert.Null(older.ClosurePublicUntil);
        Assert.False(older.IsClosurePublicAt(Now));
    }

    private static Listing CreateDraft()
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

    private static Listing CreatePublished()
    {
        Listing listing = CreateDraft();
        listing.Publish();
        return listing;
    }
}
