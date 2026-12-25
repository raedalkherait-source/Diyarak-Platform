using Diyarak.Platform.Listing;
using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingExpiryTests
{
    private static readonly DateTimeOffset PublishedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = PublishedAt.AddDays(70);

    [Fact]
    public void Publishing_or_approving_a_listing_confirms_it_at_that_time()
    {
        Listing published = CreateReadyDraft();
        Assert.Null(published.ConfirmedAt);
        published.Publish(PublishedAt);

        Listing approved = CreateReadyDraft();
        approved.SubmitForReview(PublishedAt);
        Assert.Null(approved.ConfirmedAt);
        approved.Approve(Later);

        Assert.Equal(PublishedAt, published.ConfirmedAt);
        Assert.Equal(Later, approved.ConfirmedAt);
    }

    [Fact]
    public void Only_a_published_listing_can_be_confirmed_as_still_available()
    {
        Listing listing = CreatePublished();

        listing.ConfirmAvailable(Later);

        Assert.Equal(Later, listing.ConfirmedAt);
        Assert.Throws<InvalidOperationException>(() => CreateReadyDraft().ConfirmAvailable(Later));

        listing.Pause();
        Assert.Throws<InvalidOperationException>(() => listing.ConfirmAvailable(Later.AddDays(1)));
        Assert.Equal(Later, listing.ConfirmedAt);
    }

    [Fact]
    public void An_expired_listing_is_paused_until_its_publisher_resumes_it_which_confirms_it()
    {
        Listing listing = CreatePublished();

        listing.Expire(Later);

        Assert.Equal((ListingStatus.Paused, (DateTimeOffset?)Later, (DateTimeOffset?)PublishedAt), (listing.Status, listing.ExpiredAt, listing.ConfirmedAt));
        Assert.False(listing.IsPubliclyVisible);
        Assert.Throws<InvalidOperationException>(() => listing.Expire(Later));

        listing.Resume(Later.AddDays(1));

        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)null, (DateTimeOffset?)Later.AddDays(1)), (listing.Status, listing.ExpiredAt, listing.ConfirmedAt));
    }

    [Fact]
    public void Resuming_without_a_time_keeps_the_last_confirmation()
    {
        Listing listing = CreatePublished();
        listing.Pause();

        listing.Resume();

        Assert.Equal(PublishedAt, listing.ConfirmedAt);
    }

    [Fact]
    public void Only_a_published_listing_can_expire()
    {
        Listing paused = CreatePublished();
        paused.Pause();
        Listing pending = CreateReadyDraft();
        pending.SubmitForReview(PublishedAt);

        foreach (Listing listing in new[] { CreateReadyDraft(), paused, pending })
            Assert.Throws<InvalidOperationException>(() => listing.Expire(Later));

        Assert.Null(paused.ExpiredAt);
    }

    [Fact]
    public void Suspending_or_closing_an_expired_listing_forgets_the_expiry()
    {
        Listing suspended = CreatePublished();
        suspended.Expire(Later);
        Listing closed = CreatePublished();
        closed.Expire(Later);

        suspended.Suspend("صور مضللة");
        closed.Close(ListingClosureReason.Sold);

        Assert.Null(suspended.ExpiredAt);
        Assert.Null(closed.ExpiredAt);
    }

    [Fact]
    public void Only_a_published_listing_can_be_asked_to_confirm_it_and_asking_again_replaces_the_time()
    {
        Listing listing = CreatePublished();

        listing.RequestConfirmation(Later);
        listing.RequestConfirmation(Later.AddDays(2));

        Assert.Equal(Later.AddDays(2), listing.ConfirmationRequestedAt);
        Assert.Throws<InvalidOperationException>(() => CreateReadyDraft().RequestConfirmation(Later));

        Listing paused = CreatePublished();
        paused.Pause();
        Assert.Throws<InvalidOperationException>(() => paused.RequestConfirmation(Later));
        Assert.Null(paused.ConfirmationRequestedAt);
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("pause")]
    [InlineData("expire")]
    [InlineData("suspend")]
    [InlineData("close")]
    public void Confirming_the_listing_or_taking_it_off_answers_the_request(string change)
    {
        Listing listing = CreatePublished();
        listing.RequestConfirmation(Later);

        switch (change)
        {
            case "confirm":
                listing.ConfirmAvailable(Later.AddDays(1));
                break;
            case "pause":
                listing.Pause();
                break;
            case "expire":
                listing.Expire(Later.AddDays(7));
                break;
            case "suspend":
                listing.Suspend("صور مضللة");
                break;
            default:
                listing.Close(ListingClosureReason.Sold);
                break;
        }

        Assert.Null(listing.ConfirmationRequestedAt);
    }

    [Fact]
    public void Reinstating_with_a_time_starts_the_period_again()
    {
        Listing restarted = CreatePublished();
        restarted.Suspend("صور مضللة");
        Listing kept = CreatePublished();
        kept.Suspend("صور مضللة");

        restarted.Reinstate(Later);
        kept.Reinstate();

        Assert.Equal(Later, restarted.ConfirmedAt);
        Assert.Equal(PublishedAt, kept.ConfirmedAt);
    }

    private static Listing CreatePublished()
    {
        Listing listing = CreateReadyDraft();
        listing.Publish(PublishedAt);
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
