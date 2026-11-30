using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingContextValueObjectTests
{
    [Fact]
    public void Different_publishing_roles_are_not_equal()
    {
        var a = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var b = new ListingContext(PublishingRole.Tenant, TransactionIntent.Sell);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_transaction_intents_are_not_equal()
    {
        var a = new ListingContext(PublishingRole.Owner, TransactionIntent.Sell);
        var b = new ListingContext(PublishingRole.Owner, TransactionIntent.Rent);
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData(PublishingRole.Owner, TransactionIntent.Sell)]
    [InlineData(PublishingRole.Owner, TransactionIntent.Rent)]
    [InlineData(PublishingRole.Owner, TransactionIntent.RentForLimitedPeriod)]
    [InlineData(PublishingRole.Tenant, TransactionIntent.Sell)]
    [InlineData(PublishingRole.ProfessionalOrAgent, TransactionIntent.Rent)]
    public void All_valid_combinations_are_accepted(PublishingRole role, TransactionIntent intent)
    {
        var context = new ListingContext(role, intent);
        Assert.Equal(role, context.PublishingRole);
        Assert.Equal(intent, context.TransactionIntent);
    }

    [Fact]
    public void Undefined_publishing_role_99_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ListingContext((PublishingRole)99, TransactionIntent.Sell));
    }

    [Fact]
    public void Undefined_transaction_intent_99_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ListingContext(PublishingRole.Owner, (TransactionIntent)99));
    }
}
