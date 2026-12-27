using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class RateLimitingTests
{
    [Fact]
    public async Task Requests_beyond_client_permit_limit_return_429_with_retry_after()
    {
        using var factory = new TestApiFactory(permitLimit: 2);
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);

        HttpResponseMessage rejected = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Public_listing_routes_are_rate_limited()
    {
        using var factory = new TestApiFactory(permitLimit: 1);
        using HttpClient client = factory.CreateClient();

        _ = await client.GetAsync("/");

        HttpResponseMessage rejected = await client.GetAsync(
            "/api/market/public/listings?page=0");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Photos_have_a_limit_of_their_own()
    {
        using var factory = new TestApiFactory(permitLimit: 1, photoPermitLimit: 2);
        using HttpClient client = factory.CreateClient();
        const string photo = "/api/market/public/listings/unknown/photos/unknown";

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.GetAsync(photo)).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.GetAsync(photo)).StatusCode);
        HttpResponseMessage rejected = await client.GetAsync(photo);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.Contains("Retry-After"));

        // Photos did not use up what is left for everything else.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/")).StatusCode);
    }

    [Fact]
    public void Photo_limit_covers_every_route_that_serves_photo_content()
    {
        using var factory = new TestApiFactory(permitLimit: 1);

        string[] routes =
        [
            .. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
                .OfType<RouteEndpoint>()
                .Where(endpoint => string.Equals(
                    endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName, "photo", StringComparison.Ordinal))
                .Select(endpoint => endpoint.RoutePattern.RawText!)
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(
            [
                "/api/market/contractor/{contractorId}/photos/{photoId}/content",
                "/api/market/listings/{listingId}/photos/{photoId}/content",
                "/api/market/offplan/{projectId}/photos/{photoId}/content",
                "/api/market/public/contractors/{contractorId}/photos/{photoId}",
                "/api/market/public/listings/{listingId}/photos/{photoId}",
                "/api/market/public/offplan/{projectId}/photos/{photoId}",
                "/api/moderation/contractors/{contractorId}/photos/{photoId}/content",
                "/api/moderation/listings/{listingId}/photos/{photoId}/content",
                "/api/moderation/projects/{projectId}/photos/{photoId}/content",
            ],
            routes);
    }

    [Fact]
    public async Task Health_probes_are_not_rate_limited()
    {
        using var factory = new TestApiFactory(permitLimit: 1);
        using HttpClient client = factory.CreateClient();

        for (int i = 0; i < 3; i++)
        {
            HttpResponseMessage response = await client.GetAsync("/health/live");
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }

    [Fact]
    public async Task Root_endpoint_does_not_disclose_environment()
    {
        using var factory = new TestApiFactory(permitLimit: 10);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/");
        using JsonDocument document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.False(document.RootElement.TryGetProperty("environment", out _));
    }

    private sealed class TestApiFactory(int permitLimit, int photoPermitLimit = 100) : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            builder.ConfigureHostConfiguration(
                configuration =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Postgres"] =
                                "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                            ["Authentication:Enabled"] = "false",
                            ["RateLimiting:PermitLimit"] =
                                permitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["RateLimiting:WindowSeconds"] = "3600",
                            ["RateLimiting:Photo:PermitLimit"] =
                                photoPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        });
                });

            return base.CreateHost(builder);
        }
    }
}
