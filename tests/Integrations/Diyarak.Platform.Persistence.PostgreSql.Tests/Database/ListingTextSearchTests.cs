using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Words that a visitor looks for in listings (ADR-0219).</summary>
[Collection(DatabaseTests.Name)]
public sealed class ListingTextSearchTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task All_words_are_looked_for_in_the_headline_and_the_description()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IMarketListingRepository listings = scope.ServiceProvider.GetRequiredService<IMarketListingRepository>();
        IMarketPropertyRepository properties = scope.ServiceProvider.GetRequiredService<IMarketPropertyRepository>();
        IPublishedListingQuery query = scope.ServiceProvider.GetRequiredService<IPublishedListingQuery>();
        var publisher = Guid.NewGuid();

        MarketListing plain = await AddAsync("شقة مشمسة", null);
        await AddAsync("شقة بمصعد", "قريبة من السوق");
        await AddAsync("بيت عربي", "فيه المصعد، وشرفة مشمسة 100%");

        Assert.Equal("بيت عربي|شقة بمصعد", await FindAsync("مصعد"));
        Assert.Equal("بيت عربي", await FindAsync("شرفه المصعد"));
        Assert.Equal("شقة بمصعد", await FindAsync("شقة السوق"));
        Assert.Equal("", await FindAsync("مسبح"));
        Assert.Equal("", await FindAsync("%"));

        // A changed text is found by its new words.
        plain.SetDescription(new ListingDescription("مع مسبح"));
        await using (AsyncServiceScope later = database.Services.CreateAsyncScope())
            Assert.True(await later.ServiceProvider.GetRequiredService<IMarketListingRepository>().TrySaveAsync(plain, plain.Version));
        Assert.Equal("شقة مشمسة", await FindAsync("مسبح"));

        async Task<string> FindAsync(string text)
        {
            IReadOnlyList<PublishedListingProjection> found = await query.ListPageAsync(
                0, 20, new PublishedListingSearchCriteria { PublisherUserId = publisher, Text = text });
            return string.Join('|', found.Select(item => item.Listing.Headline!.Value).Order(StringComparer.Ordinal));
        }

        async Task<MarketListing> AddAsync(string headline, string? description)
        {
            var property = new MarketProperty(Guid.NewGuid(), PropertyCategory.Apartment, new PropertyAddress(null, null, null, "حلب"), ownerUserId: publisher);
            await properties.AddAsync(property);
            var listing = new MarketListing(Guid.NewGuid(), publisher, new ListingSubjectReference(property.Id, MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline(headline));
            listing.SetDescription(description is null ? null : new ListingDescription(description));
            listing.SetPrice(ListingPrice.OnRequest());
            listing.Publish(DateTimeOffset.UtcNow);
            await listings.AddAsync(listing);
            return listing;
        }
    }
}
