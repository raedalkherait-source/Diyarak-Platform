using System.Collections.Frozen;
using System.Text;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application.SavedSearches;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Diyarak.Api.Market;

/// <summary>Saved searches with in-site "new since last visit" counts (ADR-0066).</summary>
public static class MarketSavedSearchEndpointRouteBuilderExtensions
{
    private const string SavedSearchesPath = "/api/market/saved-searches";

    /// <summary>Filter keys of the public search; paging and anything else are dropped.</summary>
    private static readonly FrozenSet<string> FilterKeys = FrozenSet.ToFrozenSet(
    [
        "transactionIntent", "propertyCategory", "commercialSubtype",
        "city", "postalCode", "governorate", "district",
        "priceMin", "priceMax", "priceCurrency",
        "livingAreaMin", "livingAreaMax", "livingAreaUnit",
        "totalRoomsMin", "totalRoomsMax", "bedroomCountMin", "bedroomCountMax",
        "bathroomCountMin", "bathroomCountMax", "furnishingQuality", "propertyFeature",
        "constructionYearMin", "constructionYearMax", "parkingSpaceCountMin", "parkingSpaceCountMax",
        "legalTitleType", "finishingLevel", "floorMin", "floorMax", "bbox", "q", "availableBy", "negotiable",
    ], StringComparer.Ordinal);

    public static IEndpointRouteBuilder MapMarketSavedSearchEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet(SavedSearchesPath, ListAsync).RequireMappedUserManagement().WithTags("Saved Searches").WithSummary("List saved searches").WithName("ListSavedSearches");
        endpoints.MapPost(SavedSearchesPath, CreateAsync).RequireMappedUserManagement().WithTags("Saved Searches").WithSummary("Save a search").WithName("CreateSavedSearch");
        endpoints.MapPost($"{SavedSearchesPath}/{{searchId}}/seen", MarkSeenAsync).RequireMappedUserManagement().WithTags("Saved Searches").WithSummary("Mark new results as seen").WithName("MarkSavedSearchSeen");
        endpoints.MapDelete($"{SavedSearchesPath}/{{searchId}}", DeleteAsync).RequireMappedUserManagement().WithTags("Saved Searches").WithSummary("Delete a saved search").WithName("DeleteSavedSearch");
        endpoints.MapPut($"{SavedSearchesPath}/{{searchId}}/alerts", SetAlertsAsync).RequireMappedUserManagement().WithTags("Saved Searches").WithSummary("Configure alert preferences").WithName("SetSavedSearchAlerts");

        endpoints.MapPost("/api/market/public/saved-search-alerts/stop", StopAlertsAsync).AllowAnonymous().WithTags("Saved Searches").WithSummary("Stop all alerts with the link from one of them").WithName("StopSavedSearchAlerts");

        return endpoints;
    }

    /// <summary>
    /// Keeps only search filters, sorts them so equivalent searches compare equal, and checks that
    /// the public search accepts them. Returns <c>null</c> when the query is not a valid search.
    /// </summary>
    internal static string? Canonicalize(string? query)
    {
        if (query is null || query.Length > SavedSearchErrors.MaximumQueryLength)
            return null;

        Dictionary<string, StringValues> parsed = QueryHelpers.ParseQuery(query);
        var canonical = new StringBuilder();

        foreach ((string key, StringValues values) in parsed
                     .Where(pair => FilterKeys.Contains(pair.Key))
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            foreach (string? value in values.Order(StringComparer.Ordinal))
            {
                if (canonical.Length > 0)
                    canonical.Append('&');

                canonical.Append(Uri.EscapeDataString(key)).Append('=').Append(Uri.EscapeDataString(value ?? string.Empty));
            }
        }

        string result = canonical.ToString();
        return result.Length <= SavedSearchErrors.MaximumQueryLength && Parse(result) is not null ? result : null;
    }

    /// <summary>Parses a stored canonical query into criteria; <c>null</c> if it is no longer valid.</summary>
    internal static PublishedListingSearchCriteria? Parse(string query)
    {
        var collection = new QueryCollection(QueryHelpers.ParseQuery(query));

        return PublicMarketListingEndpointRouteBuilderExtensions.TryParseSearchCriteria(
                collection,
                out PublishedListingSearchCriteria? criteria)
            ? criteria ?? new PublishedListingSearchCriteria()
            : null;
    }

    internal static async Task<IResult> ListAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListSavedSearchesUseCase useCase,
        SavedSearchAlertOptions alerts,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<SavedSearchSummary>> result =
            await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), Parse, cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        httpContext.Response.Headers.CacheControl = "no-store";

        return Results.Ok(new SavedSearchListResponse(
            [.. result.Value.Select(summary => new SavedSearchResponse(
                summary.Search.Id,
                summary.Search.Name,
                summary.Search.Query,
                summary.Search.CreatedAt,
                summary.Search.LastSeenAt,
                summary.NewListingCount,
                summary.NewListingCountCapped,
                summary.Search.AlertsEnabled,
                alerts.Enabled))]));
    }

    internal static async Task<IResult> CreateAsync(
        CreateSavedSearchRequest? request,
        IAuthenticatedActorAccessor actorAccessor,
        CreateSavedSearchUseCase useCase,
        SavedSearchAlertOptions alerts,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string? query = Canonicalize(request?.Query);

        if (request is null || query is null)
            return ErrorResultMapper.ToProblemResult(SavedSearchErrors.InvalidRequest, httpContext);

        Result<SavedSearch> result = await useCase.ExecuteAsync(
            actorAccessor.GetRequiredUserId(),
            request.Name ?? string.Empty,
            query,
            cancellationToken);

        return result.IsSuccess
            ? Results.Created(
                $"{SavedSearchesPath}/{result.Value.Id}",
                new SavedSearchResponse(result.Value.Id, result.Value.Name, result.Value.Query, result.Value.CreatedAt, result.Value.LastSeenAt, 0, false, false, alerts.Enabled))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> MarkSeenAsync(
        string searchId,
        IAuthenticatedActorAccessor actorAccessor,
        MarkSavedSearchSeenUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(searchId, out Guid parsed) || parsed == Guid.Empty)
            return ErrorResultMapper.ToProblemResult(SavedSearchErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), parsed, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> DeleteAsync(
        string searchId,
        IAuthenticatedActorAccessor actorAccessor,
        DeleteSavedSearchUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(searchId, out Guid parsed) || parsed == Guid.Empty)
            return ErrorResultMapper.ToProblemResult(SavedSearchErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), parsed, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> SetAlertsAsync(
        string searchId,
        SetAlertsRequest? request,
        IAuthenticatedActorAccessor actorAccessor,
        SetSavedSearchAlertsUseCase useCase,
        SavedSearchAlertOptions alerts,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(searchId, out Guid parsed) || request?.Enabled is not { } enabled)
            return ErrorResultMapper.ToProblemResult(SavedSearchErrors.InvalidRequest, httpContext);

        // Nobody is told that messages will come where the server sends none (ADR-0253).
        if (enabled && !alerts.Enabled)
            return ErrorResultMapper.ToProblemResult(SavedSearchErrors.AlertsUnavailable, httpContext);

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), parsed, enabled, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> StopAlertsAsync(
        StopAlertsRequest? request,
        AlertStopTokens tokens,
        StopSavedSearchAlertsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(tokens.Read(request?.Token) ?? Guid.Empty, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal sealed record StopAlertsRequest(string? Token);

    internal sealed record SetAlertsRequest(bool? Enabled);

    internal sealed record CreateSavedSearchRequest(string? Name, string? Query);

    internal sealed record SavedSearchResponse(
        Guid SearchId,
        string Name,
        string Query,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastSeenAt,
        int NewListingCount,
        bool NewListingCountCapped,
        bool AlertsEnabled,
        bool AlertsAvailable);

    internal sealed record SavedSearchListResponse(IReadOnlyList<SavedSearchResponse> Items);
}
