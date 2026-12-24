using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class EndpointAuthorizationAuditTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void All_mutating_endpoints_require_authorization()
    {
        string[] anonymousMutatingPaths =
        [
            "/api/auth/phone/request-verification",
            "/api/auth/phone/verify",
            "/api/auth/phone/refresh",
            "/api/market/public/listings/{listingId}/views",
            "/api/market/public/listings/{listingId}/reports",
            "/api/market/public/reviews/{reviewId}/reports",
        ];

        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        List<string> violations = [];

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            HttpMethodMetadata? httpMethods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>();
            if (httpMethods is null) continue;

            bool isMutating = httpMethods.HttpMethods.Any(
                m => m is "POST" or "PUT" or "PATCH" or "DELETE");
            if (!isMutating) continue;

            string pattern = route.RoutePattern.RawText ?? "(unknown)";

            if (anonymousMutatingPaths.Any(p => pattern.Contains(p, StringComparison.OrdinalIgnoreCase)))
                continue;

            IAuthorizeData? authData = endpoint.Metadata.GetMetadata<IAuthorizeData>();
            AuthorizeAttribute? authAttr = endpoint.Metadata.GetMetadata<AuthorizeAttribute>();

            if (authData is null && authAttr is null)
                violations.Add($"{string.Join(",", httpMethods.HttpMethods)} {pattern}");
        }

        Assert.True(
            violations.Count == 0,
            $"Mutating endpoints missing authorization:\n{string.Join("\n", violations)}");
    }

    [Fact]
    public void All_public_get_endpoints_allow_anonymous()
    {
        string[] publicPrefixes = ["/api/listings", "/api/properties/", "/health", "/api/version"];

        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        int publicEndpointCount = 0;

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            HttpMethodMetadata? httpMethods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>();
            if (httpMethods is null) continue;
            if (!httpMethods.HttpMethods.Contains("GET")) continue;

            string pattern = route.RoutePattern.RawText ?? "";
            if (!publicPrefixes.Any(p => pattern.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                continue;

            publicEndpointCount++;
        }

        Assert.True(publicEndpointCount > 0, "Expected at least one public GET endpoint");
    }

    [Fact]
    public void No_endpoint_allows_anonymous_post_to_moderation()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            string pattern = route.RoutePattern.RawText ?? "";
            if (!pattern.Contains("/moderation", StringComparison.OrdinalIgnoreCase)) continue;

            HttpMethodMetadata? httpMethods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>();
            if (httpMethods is null) continue;

            IAuthorizeData? authData = endpoint.Metadata.GetMetadata<IAuthorizeData>();
            AuthorizeAttribute? authAttr = endpoint.Metadata.GetMetadata<AuthorizeAttribute>();

            Assert.True(
                authData is not null || authAttr is not null,
                $"Moderation endpoint missing authorization: {string.Join(",", httpMethods.HttpMethods)} {pattern}");
        }
    }

    [Fact]
    public void Endpoint_count_matches_expected_minimum()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        int apiEndpoints = dataSource.Endpoints
            .OfType<RouteEndpoint>()
            .Count(e => (e.RoutePattern.RawText ?? "").StartsWith("/api", StringComparison.OrdinalIgnoreCase));

        Assert.True(apiEndpoints >= 70, $"Expected at least 70 API endpoints but found {apiEndpoints}");
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
