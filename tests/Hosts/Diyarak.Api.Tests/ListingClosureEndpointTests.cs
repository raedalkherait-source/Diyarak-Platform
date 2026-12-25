using System.Net;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class ListingClosureEndpointTests
{
    [Fact]
    public async Task Anyone_can_read_that_a_listing_was_sold_and_nothing_private()
    {
        MarketListing listing = CreatePublished();
        listing.Close(ListingClosureReason.Sold, DateTimeOffset.UtcNow);
        using var factory = new ClosureApiFactory(listing);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/listings/{listing.Id}/closure");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-cache, public", string.Join(", ", response.Headers.CacheControl!.ToString().Split(", ").Order(StringComparer.Ordinal)));
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            [
                ("listingId", listing.Id.ToString()),
                ("reason", "Sold"),
                ("transactionIntent", "Sell"),
                ("propertyCategory", "CommercialProperty"),
                ("commercialSubtype", "Retail"),
                ("governorate", "Damascus"),
            ],
            body.RootElement.EnumerateObject().Select(property => (property.Name, property.Value.GetString())));

        // The listing itself stays hidden.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/listings/{listing.Id}")).StatusCode);
    }

    [Fact]
    public async Task Withdrawn_and_unknown_listings_answer_404_and_a_malformed_id_400()
    {
        MarketListing withdrawn = CreatePublished();
        withdrawn.Close(ListingClosureReason.Withdrawn, DateTimeOffset.UtcNow);
        using var factory = new ClosureApiFactory(withdrawn);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/listings/{withdrawn.Id}/closure");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl is { NoStore: true });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/listings/{Guid.NewGuid()}/closure")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/market/public/listings/not-a-guid/closure")).StatusCode);
    }

    [Fact]
    public async Task Owners_see_when_they_closed_a_listing_and_until_when_everyone_sees_it_was_sold()
    {
        var closedAt = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        MarketListing listing = CreatePublished();
        listing.Close(ListingClosureReason.Sold, closedAt);
        using var factory = new ClosureApiFactory(listing);
        using HttpClient client = factory.ClientFor(listing.PublisherUserId);

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync($"/api/market/listings/{listing.Id}"));

        Assert.Equal(closedAt, body.RootElement.GetProperty("closedAt").GetDateTimeOffset());
        Assert.Equal(closedAt.AddDays(90), body.RootElement.GetProperty("closurePublicUntil").GetDateTimeOffset());
    }

    private static MarketListing CreatePublished()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("محل في شارع الحمرا"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish();
        return listing;
    }

    private sealed class ClosureApiFactory(MarketListing listing) : TestApiFactoryBase
    {
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IMarketListingRepository>();
            services.AddSingleton<IMarketListingRepository>(new Listings(listing));
            services.RemoveAll<IMarketPropertyRepository>();
            services.AddSingleton<IMarketPropertyRepository>(new Properties(listing.SubjectReference.SubjectId));
        }
    }

    private sealed class Listings(MarketListing listing) : IMarketListingRepository
    {
        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(listing.Id == listingId ? listing : null);

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task AddAsync(MarketListing added, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(MarketListing saved, long expectedVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Properties(Guid id) : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default)
        {
            if (propertyId != id)
                return Task.FromResult<MarketProperty?>(null);

            return Task.FromResult<MarketProperty?>(new MarketProperty(
                id,
                PropertyCategory.CommercialProperty,
                new PropertyAddress("شارع الحمرا", "1", null, "دمشق", null, SyrianGovernorate.Damascus),
                commercialSubtype: CommercialPropertySubtype.Retail));
        }

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task AddAsync(MarketProperty added, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(MarketProperty saved, long expectedVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
