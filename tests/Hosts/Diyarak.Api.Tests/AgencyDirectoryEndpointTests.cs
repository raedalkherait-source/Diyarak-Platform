using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

/// <summary>The public directory of agencies (ADR-0200).</summary>
public sealed class AgencyDirectoryEndpointTests
{
    [Fact]
    public async Task Visitors_get_the_public_details_of_agencies_and_nothing_else()
    {
        using var factory = new Factory();
        using HttpClient client = factory.CreateClient();

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/public/agencies?governorate=Aleppo&q=%20الأمل%20%20حلب&page=3"));

        Assert.Equal(("Aleppo", "الأمل|حلب", 40, 20), factory.Query.Asked);
        Assert.True(body.RootElement.GetProperty("hasMore").GetBoolean());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("مكتب الأمل", item.GetProperty("name").GetString());
        Assert.Equal(7, item.GetProperty("publishedListings").GetInt32());
        Assert.Equal(4.5, item.GetProperty("averageRating").GetDouble());
        Assert.False(item.GetProperty("verified").GetBoolean());
        Assert.False(item.TryGetProperty("ownerUserId", out _));
        Assert.False(item.TryGetProperty("registrationNumber", out _));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=501")]
    [InlineData("page=x")]
    [InlineData("governorate=Narnia")]
    [InlineData("q=%00")]
    public async Task Odd_requests_are_refused(string query)
    {
        using var factory = new Factory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/market/public/agencies?{query}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/market/public/agencies?q={new string('a', 101)}")).StatusCode);
    }

    private sealed class Factory : TestApiFactoryBase
    {
        public RecordingQuery Query { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAgencyDirectoryQuery>();
            services.AddSingleton<IAgencyDirectoryQuery>(Query);
        }
    }

    private sealed class RecordingQuery : IAgencyDirectoryQuery
    {
        public (string? Governorate, string Words, int Skip, int Take) Asked { get; private set; }

        public Task<AgencyDirectoryPage> ListAsync(string? governorate, IReadOnlyCollection<string> words, int skip, int take, CancellationToken cancellationToken = default)
        {
            Asked = (governorate, string.Join('|', words), skip, take);
            Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب الأمل", null, "Aleppo", "حلب");
            return Task.FromResult(new AgencyDirectoryPage([new AgencyInDirectory(agency, 7, 4.5, 2)], true));
        }
    }
}
