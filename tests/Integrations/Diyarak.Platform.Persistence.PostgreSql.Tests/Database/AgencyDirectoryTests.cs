using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class AgencyDirectoryTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task The_directory_shows_verified_agencies_first_and_others_only_with_a_published_listing()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IAgencyDirectoryQuery directory = services.GetRequiredService<IAgencyDirectoryQuery>();
        IReviewRepository reviews = services.GetRequiredService<IReviewRepository>();
        // Other tests share the database, so these are found by a word of their own.
        string mark = Guid.NewGuid().ToString("N");
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Agency busy = await AddAsync("شركة الأمانة", "حمص", published: 2);
        Agency small = await AddAsync("مكتب إدلب_1", "إدلب", published: 1);
        await AddAsync("بلا إعلانات", "حلب");
        Agency verified = await AddAsync("مكتب موثق", "حلب", verified: true);
        await AddAsync("موقوف", "حلب", published: 3, suspended: true);
        Assert.True(await reviews.TryAddAsync(Review.Create(Guid.NewGuid(), Guid.NewGuid(), busy.Id, ReviewSubjectType.Agency, 5, null, now)));
        Assert.True(await reviews.TryAddAsync(Review.Create(Guid.NewGuid(), Guid.NewGuid(), busy.Id, ReviewSubjectType.Agency, 2, null, now)));

        AgencyDirectoryPage all = await directory.ListAsync(null, [mark], 0, 10);
        Assert.Equal([verified.Id, busy.Id, small.Id], all.Items.Select(item => item.Agency.Id));
        Assert.Equal([0, 2, 1], all.Items.Select(item => item.PublishedListings));
        Assert.Equal((3.5, 2), (all.Items[1].AverageRating, all.Items[1].ReviewCount));
        Assert.Equal((null, 0), (all.Items[0].AverageRating, all.Items[0].ReviewCount));
        Assert.False(all.HasMore);

        AgencyDirectoryPage second = await directory.ListAsync(null, [mark], 1, 1);
        Assert.Equal(busy.Id, Assert.Single(second.Items).Agency.Id);
        Assert.True(second.HasMore);

        // The city counts too, spellings do not matter, and a sign that has a meaning in SQL is an ordinary one.
        Assert.Equal(busy.Id, Assert.Single((await directory.ListAsync(null, [mark, "الامانه", "حمص"], 0, 10)).Items).Agency.Id);
        Assert.Equal(small.Id, Assert.Single((await directory.ListAsync(null, [mark, "ادلب_"], 0, 10)).Items).Agency.Id);
        Assert.Empty((await directory.ListAsync(null, [mark, "%حلب"], 0, 10)).Items);
        Assert.Empty((await directory.ListAsync("Homs", [mark], 0, 10)).Items);
        Assert.Equal(3, (await directory.ListAsync("Aleppo", [mark], 0, 10)).Items.Count);

        async Task<Agency> AddAsync(string name, string city, int published = 0, bool verified = false, bool suspended = false)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), $"{name} {mark}", null, "Aleppo", city);
            if (verified)
            {
                agency.RequestVerification("1");
                agency.Verify(now);
            }

            if (suspended)
                agency.Suspend("سبب");

            Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));

            // One more is a draft.
            for (int number = 0; number <= published; number++)
            {
                MarketListing listing = new(
                    Guid.NewGuid(),
                    agency.OwnerUserId,
                    new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
                listing.SetContext(new ListingContext(PublishingRole.ProfessionalOrAgent, TransactionIntent.Sell));
                listing.SetHeadline(new ListingHeadline("شقة"));
                listing.SetPrice(ListingPrice.Known(new Money(1000m, Currency.Create("USD"))));
                if (number < published)
                    listing.Publish(now);
                await services.GetRequiredService<IMarketListingRepository>().AddAsync(listing);
            }

            return agency;
        }
    }
}
