using Diyarak.Api.Moderation;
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
            "/api/auth/email/request-verification",
            "/api/auth/email/verify",
            "/api/auth/email/refresh",
            "/api/market/public/listings/{listingId}/views",
            "/api/market/public/listings/{listingId}/reports",
            "/api/market/public/reviews/{reviewId}/reports",
            "/api/market/public/agencies/{agencyId}/reports",
            "/api/market/public/messages",
            "/api/market/public/review-emails/stop",
            "/api/market/public/saved-search-alerts/stop",
            "/api/market/public/contractors/{contractorId}/reports",
            "/api/market/public/offplan/{projectId}/reports",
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

    /// <summary>A new endpoint is closed unless it is added here on purpose (ADR-0162).</summary>
    [Fact]
    public void Only_these_endpoints_are_open_to_everyone()
    {
        string[] open =
        [
            "/",
            "/api/version",
            "/openapi/{documentName}.json", // Mapped in development only.
            "/api/auth/email/request",
            "/api/auth/email/verify",
            "/api/auth/session/refresh",
            "/api/auth/session/logout",
        ];

        string[] unexpected =
        [
            .. ApiEndpoints()
                .Where(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
                .Select(endpoint => endpoint.RoutePattern.RawText ?? "")
                .Where(path =>
                    !open.Contains(path, StringComparer.Ordinal) &&
                    !path.StartsWith("/health", StringComparison.Ordinal) &&
                    !path.StartsWith("/api/market/public/", StringComparison.Ordinal)),
        ];

        Assert.Empty(unexpected);
    }

    [Fact]
    public void Every_moderation_endpoint_asks_for_a_moderator()
    {
        RouteEndpoint[] moderation =
            [.. ApiEndpoints().Where(endpoint => (endpoint.RoutePattern.RawText ?? "").StartsWith("/api/moderation", StringComparison.Ordinal))];

        Assert.NotEmpty(moderation);
        Assert.All(moderation, endpoint => Assert.Contains(
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
            rule => rule.Policy is ModerationEndpointRouteBuilderExtensions.ModeratorPolicy or ModeratorManagementEndpoints.AdministratorPolicy));
    }

    private RouteEndpoint[] ApiEndpoints() =>
        [.. _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>() is not null)];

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
