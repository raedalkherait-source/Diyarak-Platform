using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ApiRouteContractTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static SortedSet<string> GetRegisteredRoutes(IServiceProvider services)
    {
        using IServiceScope scope = services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        SortedSet<string> routes = new(StringComparer.Ordinal);

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            HttpMethodMetadata? httpMethods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>();
            if (httpMethods is null) continue;

            string pattern = route.RoutePattern.RawText ?? "(unknown)";

            foreach (string method in httpMethods.HttpMethods)
                routes.Add($"{method} {pattern}");
        }

        return routes;
    }

    [Fact]
    public void All_expected_api_routes_are_registered()
    {
        string[] expectedRoutes =
        [
            "DELETE /api/account",
            "DELETE /api/market/agency",
            "DELETE /api/market/favorites/{listingId}",
            "DELETE /api/market/listings/{listingId}",
            "DELETE /api/market/saved-searches/{searchId}",
            "DELETE /api/moderation/moderators/{userId}",
            "DELETE /api/moderation/transfers/{userId:guid}",
            "GET /api/account/export",
            "GET /api/market/agency",
            "GET /api/market/contact-phone",
            "GET /api/market/review-emails",
            "GET /api/market/contractor",
            "GET /api/market/decisions/news",
            "GET /api/market/favorites",
            "GET /api/market/favorites/ended",
            "GET /api/market/favorites/news",
            "GET /api/market/favorites/{listingId}",
            "GET /api/market/listings",
            "GET /api/market/listings/review-before-publication",
            "GET /api/market/listings/statistics",
            "GET /api/market/listings/{listingId}",
            "GET /api/market/listings/{listingId}/photos",
            "GET /api/market/offplan/{projectId}/photos",
            "GET /api/market/contractor/{contractorId}/photos",
            "GET /api/market/listings/{listingId}/photos/{photoId}/content",
            "GET /api/market/offplan/{projectId}/photos/{photoId}/content",
            "GET /api/market/contractor/{contractorId}/photos/{photoId}/content",
            "GET /api/market/listings/{listingId}/promotion",
            "GET /api/market/listings/{listingId}/statistics",
            "GET /api/market/offplan",
            "GET /api/market/payments/catalog",
            "GET /api/market/payments/news",
            "GET /api/market/payments/orders",
            "GET /api/market/properties",
            "GET /api/market/properties/{propertyId}",
            "GET /api/market/public/agencies",
            "GET /api/market/public/agencies/{agencyId}",
            "GET /api/market/public/contractors",
            "GET /api/market/public/contractors/{contractorId}",
            "GET /api/market/public/contractors/{contractorId}/contact",
            "GET /api/market/public/listings",
            "GET /api/market/public/listings/{listingId}",
            "GET /api/market/public/listings/{listingId}/closure",
            "GET /api/market/public/listings/{listingId}/contact",
            "GET /api/market/public/listings/{listingId}/photos/{photoId}",
            "GET /api/market/public/offplan/{projectId}/photos/{photoId}",
            "GET /api/market/public/contractors/{contractorId}/photos/{photoId}",
            "GET /api/market/public/offplan",
            "GET /api/market/public/offplan/{projectId}",
            "GET /api/market/public/offplan/{projectId}/contact",
            "GET /api/market/public/price-reports",
            "GET /api/market/public/price-reports/{governorate}",
            "GET /api/market/public/reviews",
            "GET /api/market/public/reviews/rating",
            "GET /api/market/quota",
            "GET /api/market/saved-searches",
            "GET /api/moderation/access",
            "GET /api/moderation/agencies/",
            "GET /api/moderation/agencies/search",
            "GET /api/moderation/agencies/{agencyId}",
            "GET /api/moderation/agencies/{agencyId}/packages",
            "GET /api/moderation/agency-reports",
            "GET /api/moderation/changed",
            "GET /api/moderation/unusual-prices",
            "GET /api/moderation/waiting",
            "GET /api/moderation/contractors",
            "GET /api/moderation/listings/{listingId}",
            "GET /api/moderation/listings/{listingId}/photos/{photoId}/content",
            "GET /api/moderation/projects/{projectId}/photos/{photoId}/content",
            "GET /api/moderation/contractors/{contractorId}/photos/{photoId}/content",
            "GET /api/moderation/log",
            "GET /api/moderation/messages",
            "GET /api/moderation/moderators/",
            "GET /api/moderation/transfers/",
            "GET /api/moderation/payments/",
            "GET /api/moderation/pending",
            "GET /api/moderation/projects",
            "GET /api/moderation/publishers/stopped",
            "GET /api/moderation/publishers/{userId:guid}",
            "GET /api/moderation/queue",
            "GET /api/moderation/reviews",
            "GET /api/moderation/reviews/reported",
            "GET /api/moderation/suspended",
            "HEAD /api/market/public/listings",
            "HEAD /api/market/public/listings/{listingId}",
            "HEAD /api/market/public/listings/{listingId}/photos/{photoId}",
            "HEAD /api/market/public/offplan/{projectId}/photos/{photoId}",
            "HEAD /api/market/public/contractors/{contractorId}/photos/{photoId}",
            "PATCH /api/market/listings/{listingId}",
            "POST /api/market/agency/review-request",
            "POST /api/market/agency/verification",
            "POST /api/market/contractor",
            "POST /api/market/contractor/{contractorId}/review-request",
            "POST /api/market/import/csv",
            "POST /api/market/listings",
            "POST /api/market/listings/{listingId}/close",
            "POST /api/market/listings/{listingId}/confirm",
            "POST /api/market/listings/{listingId}/pause",
            "POST /api/market/listings/{listingId}/photos",
            "POST /api/market/offplan/{projectId}/photos",
            "POST /api/market/contractor/{contractorId}/photos",
            "POST /api/market/listings/{listingId}/publish",
            "POST /api/market/listings/{listingId}/review-request",
            "POST /api/market/listings/{listingId}/resume",
            "POST /api/market/listings/{listingId}/views",
            "POST /api/market/listings/{listingId}/withdraw",
            "POST /api/market/offplan",
            "POST /api/market/offplan/{projectId}/review-request",
            "POST /api/market/payments/orders",
            "POST /api/market/properties",
            "POST /api/market/public/listings/{listingId}/reports",
            "POST /api/market/public/listings/{listingId}/views",
            "POST /api/market/public/agencies/{agencyId}/reports",
            "POST /api/market/public/contractors/{contractorId}/reports",
            "POST /api/market/public/messages",
            "POST /api/market/public/saved-search-alerts/stop",
            "POST /api/market/public/review-emails/stop",
            "POST /api/market/public/offplan/{projectId}/reports",
            "POST /api/market/public/reviews/{reviewId}/reports",
            "GET /api/market/reviews/mine",
            "GET /api/market/reviews/news",
            "POST /api/market/reviews",
            "POST /api/market/saved-searches",
            "POST /api/market/saved-searches/{searchId}/seen",
            "POST /api/moderation/agencies/{agencyId}/approve",
            "POST /api/moderation/agencies/{agencyId}/dismiss-reports",
            "POST /api/moderation/agencies/{agencyId}/keep-suspended",
            "POST /api/moderation/agencies/{agencyId}/packages",
            "POST /api/moderation/agencies/{agencyId}/reinstate",
            "POST /api/moderation/agencies/{agencyId}/reject",
            "POST /api/moderation/agencies/{agencyId}/suspend",
            "POST /api/moderation/agencies/{agencyId}/verify",
            "POST /api/moderation/contractors/{contractorId}/accept-changes",
            "POST /api/moderation/contractors/{contractorId}/approve",
            "POST /api/moderation/contractors/{contractorId}/dismiss-reports",
            "POST /api/moderation/contractors/{contractorId}/keep-suspended",
            "POST /api/moderation/contractors/{contractorId}/reinstate",
            "POST /api/moderation/contractors/{contractorId}/reject",
            "POST /api/moderation/contractors/{contractorId}/suspend",
            "POST /api/moderation/listings/{listingId}/accept-changes",
            "POST /api/moderation/listings/{listingId}/approve",
            "POST /api/moderation/listings/{listingId}/dismiss-reports",
            "POST /api/moderation/listings/{listingId}/keep-suspended",
            "POST /api/moderation/listings/{listingId}/reinstate",
            "POST /api/moderation/listings/{listingId}/reject",
            "POST /api/moderation/listings/{listingId}/suspend",
            "POST /api/moderation/messages/{messageId}/close",
            "POST /api/moderation/moderators/",
            "POST /api/moderation/transfers/",
            "POST /api/moderation/unusual-prices/{listingId}/accept",
            "POST /api/moderation/payments/{orderId}/confirm",
            "POST /api/moderation/payments/{orderId}/reject",
            "POST /api/moderation/projects/{projectId}/accept-changes",
            "POST /api/moderation/projects/{projectId}/approve",
            "POST /api/moderation/projects/{projectId}/dismiss-reports",
            "POST /api/moderation/projects/{projectId}/keep-suspended",
            "POST /api/moderation/projects/{projectId}/reinstate",
            "POST /api/moderation/projects/{projectId}/reject",
            "POST /api/moderation/projects/{projectId}/suspend",
            "POST /api/moderation/publishers/{userId:guid}/allow",
            "POST /api/moderation/publishers/{userId:guid}/clear-number",
            "POST /api/moderation/publishers/{userId:guid}/stop",
            "POST /api/moderation/reviews/{reviewId}/dismiss-reports",
            "POST /api/moderation/reviews/{reviewId}/remove",
            "POST /api/moderation/reviews/{reviewId}/remove-reply",
            "PUT /api/market/agency",
            "PUT /api/market/contact-phone",
            "PUT /api/market/review-emails",
            "PUT /api/market/contractor/{contractorId}",
            "PUT /api/market/contractor/{contractorId}/publish",
            "PUT /api/market/favorites/{listingId}",
            "PUT /api/market/listings/{listingId}/photos/order",
            "PUT /api/market/reviews/{reviewId}/reply",
            "PUT /api/market/offplan/{projectId}/photos/order",
            "PUT /api/market/contractor/{contractorId}/photos/order",
            "PUT /api/market/offplan/{projectId}",
            "PUT /api/market/offplan/{projectId}/publish",
            "PUT /api/market/properties/{propertyId}",
            "PUT /api/market/saved-searches/{searchId}/alerts",
        ];

        SortedSet<string> actual = GetRegisteredRoutes(_factory.Services);

        List<string> missing = [];
        foreach (string route in expectedRoutes)
        {
            if (!actual.Contains(route))
                missing.Add(route);
        }

        Assert.True(
            missing.Count == 0,
            $"Expected routes missing from the API:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public void No_unexpected_api_routes_are_registered()
    {
        string[] knownRoutes =
        [
            "DELETE /api/account",
            "DELETE /api/market/agency",
            "DELETE /api/market/contractor/{contractorId}",
            "DELETE /api/market/favorites/{listingId}",
            "DELETE /api/market/listings/{listingId}",
            "DELETE /api/market/listings/{listingId}/photos/{photoId}",
            "DELETE /api/market/offplan/{projectId}/photos/{photoId}",
            "DELETE /api/market/contractor/{contractorId}/photos/{photoId}",
            "DELETE /api/market/offplan/{projectId}",
            "DELETE /api/market/reviews/{reviewId}",
            "DELETE /api/market/reviews/{reviewId}/reply",
            "DELETE /api/market/saved-searches/{searchId}",
            "DELETE /api/moderation/agencies/{agencyId}/packages/{packageId}",
            "DELETE /api/moderation/moderators/{userId}",
            "DELETE /api/moderation/transfers/{userId:guid}",
            "GET /",
            "GET /api/account/export",
            "GET /api/market/agency",
            "GET /api/market/contact-phone",
            "GET /api/market/review-emails",
            "GET /api/market/contractor",
            "GET /api/market/decisions/news",
            "GET /api/market/favorites",
            "GET /api/market/favorites/ended",
            "GET /api/market/favorites/news",
            "GET /api/market/favorites/{listingId}",
            "GET /api/market/listings",
            "GET /api/market/listings/review-before-publication",
            "GET /api/market/listings/statistics",
            "GET /api/market/listings/{listingId}",
            "GET /api/market/listings/{listingId}/photos",
            "GET /api/market/offplan/{projectId}/photos",
            "GET /api/market/contractor/{contractorId}/photos",
            "GET /api/market/listings/{listingId}/photos/{photoId}/content",
            "GET /api/market/offplan/{projectId}/photos/{photoId}/content",
            "GET /api/market/contractor/{contractorId}/photos/{photoId}/content",
            "GET /api/market/listings/{listingId}/promotion",
            "GET /api/market/listings/{listingId}/statistics",
            "GET /api/market/offplan",
            "GET /api/market/payments/catalog",
            "GET /api/market/payments/news",
            "GET /api/market/payments/orders",
            "GET /api/market/properties",
            "GET /api/market/properties/{propertyId}",
            "GET /api/market/public/agencies",
            "GET /api/market/public/agencies/{agencyId}",
            "GET /api/market/public/contractors",
            "GET /api/market/public/contractors/{contractorId}",
            "GET /api/market/public/contractors/{contractorId}/contact",
            "GET /api/market/public/listings",
            "GET /api/market/public/listings/{listingId}",
            "GET /api/market/public/listings/{listingId}/closure",
            "GET /api/market/public/listings/{listingId}/contact",
            "GET /api/market/public/listings/{listingId}/photos/{photoId}",
            "GET /api/market/public/offplan/{projectId}/photos/{photoId}",
            "GET /api/market/public/contractors/{contractorId}/photos/{photoId}",
            "GET /api/market/public/offplan",
            "GET /api/market/public/offplan/{projectId}",
            "GET /api/market/public/offplan/{projectId}/contact",
            "GET /api/market/public/price-reports",
            "GET /api/market/public/price-reports/{governorate}",
            "GET /api/market/public/reviews",
            "GET /api/market/public/reviews/rating",
            "GET /api/market/quota",
            "GET /api/market/saved-searches",
            "GET /api/moderation/access",
            "GET /api/moderation/agencies/",
            "GET /api/moderation/agencies/search",
            "GET /api/moderation/agencies/{agencyId}",
            "GET /api/moderation/agencies/{agencyId}/packages",
            "GET /api/moderation/agency-reports",
            "GET /api/moderation/changed",
            "GET /api/moderation/unusual-prices",
            "GET /api/moderation/waiting",
            "GET /api/moderation/contractors",
            "GET /api/moderation/listings/{listingId}",
            "GET /api/moderation/listings/{listingId}/photos/{photoId}/content",
            "GET /api/moderation/projects/{projectId}/photos/{photoId}/content",
            "GET /api/moderation/contractors/{contractorId}/photos/{photoId}/content",
            "GET /api/moderation/log",
            "GET /api/moderation/messages",
            "GET /api/moderation/moderators/",
            "GET /api/moderation/transfers/",
            "GET /api/moderation/payments/",
            "GET /api/moderation/pending",
            "GET /api/moderation/projects",
            "GET /api/moderation/publishers/stopped",
            "GET /api/moderation/publishers/{userId:guid}",
            "GET /api/moderation/queue",
            "GET /api/moderation/reviews",
            "GET /api/moderation/reviews/reported",
            "GET /api/moderation/suspended",
            "GET /api/moderation/system",
            "GET /api/version",
            "GET /openapi/{documentName}.json",
            "HEAD /api/market/public/listings",
            "HEAD /api/market/public/listings/{listingId}",
            "HEAD /api/market/public/listings/{listingId}/photos/{photoId}",
            "HEAD /api/market/public/offplan/{projectId}/photos/{photoId}",
            "HEAD /api/market/public/contractors/{contractorId}/photos/{photoId}",
            "PATCH /api/market/listings/{listingId}",
            "POST /api/market/agency/review-request",
            "POST /api/market/agency/verification",
            "POST /api/market/contractor",
            "POST /api/market/contractor/{contractorId}/email-code",
            "POST /api/market/contractor/{contractorId}/email-confirmation",
            "POST /api/market/contractor/{contractorId}/review-request",
            "POST /api/market/import/csv",
            "POST /api/market/listings",
            "POST /api/market/listings/{listingId}/close",
            "POST /api/market/listings/{listingId}/confirm",
            "POST /api/market/listings/{listingId}/pause",
            "POST /api/market/listings/{listingId}/photos",
            "POST /api/market/offplan/{projectId}/photos",
            "POST /api/market/contractor/{contractorId}/photos",
            "POST /api/market/listings/{listingId}/publish",
            "POST /api/market/listings/{listingId}/review-request",
            "POST /api/market/listings/{listingId}/resume",
            "POST /api/market/listings/{listingId}/views",
            "POST /api/market/listings/{listingId}/withdraw",
            "POST /api/market/offplan",
            "POST /api/market/offplan/{projectId}/review-request",
            "POST /api/market/payments/orders",
            "POST /api/market/properties",
            "POST /api/market/public/listings/{listingId}/reports",
            "POST /api/market/public/listings/{listingId}/views",
            "POST /api/market/public/agencies/{agencyId}/reports",
            "POST /api/market/public/contractors/{contractorId}/reports",
            "POST /api/market/public/messages",
            "POST /api/market/public/saved-search-alerts/stop",
            "POST /api/market/public/review-emails/stop",
            "POST /api/market/public/offplan/{projectId}/reports",
            "POST /api/market/public/reviews/{reviewId}/reports",
            "GET /api/market/reviews/mine",
            "GET /api/market/reviews/news",
            "POST /api/market/reviews",
            "POST /api/market/saved-searches",
            "POST /api/market/saved-searches/{searchId}/seen",
            "POST /api/moderation/agencies/{agencyId}/approve",
            "POST /api/moderation/agencies/{agencyId}/dismiss-reports",
            "POST /api/moderation/agencies/{agencyId}/keep-suspended",
            "POST /api/moderation/agencies/{agencyId}/packages",
            "POST /api/moderation/agencies/{agencyId}/reinstate",
            "POST /api/moderation/agencies/{agencyId}/reject",
            "POST /api/moderation/agencies/{agencyId}/suspend",
            "POST /api/moderation/agencies/{agencyId}/verify",
            "POST /api/moderation/contractors/{contractorId}/accept-changes",
            "POST /api/moderation/contractors/{contractorId}/approve",
            "POST /api/moderation/contractors/{contractorId}/dismiss-reports",
            "POST /api/moderation/contractors/{contractorId}/keep-suspended",
            "POST /api/moderation/contractors/{contractorId}/reinstate",
            "POST /api/moderation/contractors/{contractorId}/reject",
            "POST /api/moderation/contractors/{contractorId}/suspend",
            "POST /api/moderation/listings/{listingId}/accept-changes",
            "POST /api/moderation/listings/{listingId}/approve",
            "POST /api/moderation/listings/{listingId}/dismiss-reports",
            "POST /api/moderation/listings/{listingId}/keep-suspended",
            "POST /api/moderation/listings/{listingId}/reinstate",
            "POST /api/moderation/listings/{listingId}/reject",
            "POST /api/moderation/listings/{listingId}/suspend",
            "POST /api/moderation/messages/{messageId}/close",
            "POST /api/moderation/moderators/",
            "POST /api/moderation/transfers/",
            "POST /api/moderation/unusual-prices/{listingId}/accept",
            "POST /api/moderation/payments/{orderId}/confirm",
            "POST /api/moderation/payments/{orderId}/reject",
            "POST /api/moderation/projects/{projectId}/accept-changes",
            "POST /api/moderation/projects/{projectId}/approve",
            "POST /api/moderation/projects/{projectId}/dismiss-reports",
            "POST /api/moderation/projects/{projectId}/keep-suspended",
            "POST /api/moderation/projects/{projectId}/reinstate",
            "POST /api/moderation/projects/{projectId}/reject",
            "POST /api/moderation/projects/{projectId}/suspend",
            "POST /api/moderation/publishers/{userId:guid}/allow",
            "POST /api/moderation/publishers/{userId:guid}/clear-number",
            "POST /api/moderation/publishers/{userId:guid}/stop",
            "POST /api/moderation/reviews/{reviewId}/dismiss-reports",
            "POST /api/moderation/reviews/{reviewId}/remove",
            "POST /api/moderation/reviews/{reviewId}/remove-reply",
            "PUT /api/market/agency",
            "PUT /api/market/contact-phone",
            "PUT /api/market/review-emails",
            "PUT /api/market/contractor/{contractorId}",
            "PUT /api/market/contractor/{contractorId}/publish",
            "PUT /api/market/favorites/{listingId}",
            "PUT /api/market/listings/{listingId}/photos/order",
            "PUT /api/market/reviews/{reviewId}/reply",
            "PUT /api/market/offplan/{projectId}/photos/order",
            "PUT /api/market/contractor/{contractorId}/photos/order",
            "PUT /api/market/offplan/{projectId}",
            "PUT /api/market/offplan/{projectId}/publish",
            "PUT /api/market/properties/{propertyId}",
            "PUT /api/market/saved-searches/{searchId}/alerts",
        ];

        HashSet<string> known = new(knownRoutes, StringComparer.Ordinal);
        SortedSet<string> actual = GetRegisteredRoutes(_factory.Services);

        List<string> unexpected = [];
        foreach (string route in actual)
        {
            if (!known.Contains(route))
                unexpected.Add(route);
        }

        Assert.True(
            unexpected.Count == 0,
            $"Unexpected routes in the API (update this test if intentional):\n{string.Join("\n", unexpected)}");
    }

    [Fact]
    public void Every_api_route_has_an_operation_id()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        List<string> missing = [];

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            HttpMethodMetadata? httpMethods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>();
            if (httpMethods is null) continue;

            string pattern = route.RoutePattern.RawText ?? "";
            if (!pattern.StartsWith("/api", StringComparison.OrdinalIgnoreCase))
                continue;

            IEndpointNameMetadata? nameMeta = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>();
            if (nameMeta is null || string.IsNullOrWhiteSpace(nameMeta.EndpointName))
                missing.Add($"{string.Join(",", httpMethods.HttpMethods)} {pattern}");
        }

        Assert.True(
            missing.Count == 0,
            $"API endpoints missing operation IDs:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public void Operation_ids_are_unique()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EndpointDataSource dataSource = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();

        Dictionary<string, List<string>> nameToRoutes = new(StringComparer.Ordinal);

        foreach (Endpoint endpoint in dataSource.Endpoints)
        {
            if (endpoint is not RouteEndpoint route) continue;

            IEndpointNameMetadata? nameMeta = endpoint.Metadata.GetMetadata<IEndpointNameMetadata>();
            if (nameMeta is null || string.IsNullOrWhiteSpace(nameMeta.EndpointName))
                continue;

            string pattern = route.RoutePattern.RawText ?? "(unknown)";
            if (!nameToRoutes.TryGetValue(nameMeta.EndpointName, out List<string>? routes))
            {
                routes = [];
                nameToRoutes[nameMeta.EndpointName] = routes;
            }
            routes.Add(pattern);
        }

        List<string> duplicates = [];
        foreach ((string name, List<string> routes) in nameToRoutes)
        {
            if (routes.Count > 1)
                duplicates.Add($"{name}: {string.Join(", ", routes)}");
        }

        Assert.True(
            duplicates.Count == 0,
            $"Duplicate operation IDs:\n{string.Join("\n", duplicates)}");
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
