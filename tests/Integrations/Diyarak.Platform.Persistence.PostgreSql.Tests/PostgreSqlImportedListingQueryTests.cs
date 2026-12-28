using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlImportedListingQueryTests
{
    private static readonly Guid Publisher = Guid.NewGuid();

    [Fact]
    public async Task Open_listings_of_the_publisher_under_the_headlines_are_listed_once_each()
    {
        await using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Add(context, Publisher, "شقة", ListingStatus.Draft);
        Add(context, Publisher, "شقة", ListingStatus.Published);
        Add(context, Publisher, "شقة", ListingStatus.Closed);
        Add(context, Publisher, "بيت", ListingStatus.Draft);
        Add(context, Guid.NewGuid(), "شقة", ListingStatus.Draft);
        await context.SaveChangesAsync();

        IReadOnlyList<ImportedListing> found = await new PostgreSqlImportedListingQuery(context).ListOpenAsync(Publisher, ["شقة", "أرض"]);

        var expected = new ImportedListing(
            "شقة", PublishingRole.Owner, TransactionIntent.Sell, 85_000m, "USD", PropertyCategory.Apartment, SyrianGovernorate.Aleppo, "حلب", "الفرقان", RentPeriod: null);
        Assert.Equal([expected, expected], found);
    }

    private static void Add(PlatformDbContext context, Guid publisher, string headline, ListingStatus status)
    {
        var property = new MarketPropertyRecord
        {
            Id = Guid.NewGuid(),
            OwnerUserId = publisher,
            Version = 1,
            Category = (int)PropertyCategory.Apartment,
            Governorate = (int)SyrianGovernorate.Aleppo,
            City = "حلب",
            District = "الفرقان",
        };
        context.MarketProperties.Add(property);
        context.MarketListings.Add(new MarketListingRecord
        {
            Id = Guid.NewGuid(),
            PublisherUserId = publisher,
            SubjectId = property.Id,
            SubjectType = "market.property",
            Status = (int)status,
            Version = 1,
            PublishingRole = (int)PublishingRole.Owner,
            TransactionIntent = (int)TransactionIntent.Sell,
            Headline = headline,
            PriceIsOnRequest = false,
            PriceAmount = 85_000m,
            PriceCurrency = "USD",
        });
    }
}
