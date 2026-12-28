using System.Globalization;
using Diyarak.Market.Application.Favorites;

namespace Diyarak.Api.Market;

/// <summary>Saved Listings of the signed-in user (ADR-0064).</summary>
public static class MarketFavoriteEndpointRouteBuilderExtensions
{
    private const string FavoritesPath = "/api/market/favorites";

    public static IEndpointRouteBuilder MapMarketFavoriteEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet(FavoritesPath, ListAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("List favorite listings").WithName("ListFavorites");
        endpoints.MapGet($"{FavoritesPath}/ended", ListEndedAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("List favorite listings that were sold or rented in the last 90 days").WithName("ListEndedFavorites");
        endpoints.MapGet($"{FavoritesPath}/news", ListNewsAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("List favorite listings whose price changed, and those that were sold or rented in the last 30 days").WithName("ListFavoriteNews");
        endpoints.MapGet($"{FavoritesPath}/{{listingId}}", GetStatusAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("Check if a listing is favorited").WithName("GetFavoriteStatus");
        endpoints.MapPut($"{FavoritesPath}/{{listingId}}", AddAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("Add a listing to favorites").WithName("AddFavorite");
        endpoints.MapDelete($"{FavoritesPath}/{{listingId}}", RemoveAsync).RequireMappedUserManagement().WithTags("Favorites").WithSummary("Remove a listing from favorites").WithName("RemoveFavorite");

        return endpoints;
    }

    internal static async Task<IResult> ListAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListListingFavoritesUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParsePositive(httpContext.Request.Query["page"], 1, out int page) ||
            !TryParsePositive(httpContext.Request.Query["pageSize"], 20, out int pageSize))
        {
            return ErrorResultMapper.ToProblemResult(ListingFavoriteErrors.InvalidRequest, httpContext);
        }

        Result<FavoriteListingPage> result = await useCase.ExecuteAsync(
            actorAccessor.GetRequiredUserId(),
            page,
            pageSize,
            cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        httpContext.Response.Headers.CacheControl = "no-store";

        return Results.Ok(
            new PublicMarketListingEndpointRouteBuilderExtensions.PublicMarketListingPageResponse(
                [.. result.Value.Items.Select(ToResponse)],
                result.Value.Page,
                result.Value.PageSize,
                result.Value.HasMore));
    }

    private static PublicMarketListingEndpointRouteBuilderExtensions.PublicMarketListingResponse ToResponse(PublishedListingProjection item) =>
        PublicMarketListingEndpointRouteBuilderExtensions.ToResponse(item) with
        {
            SavedPrice = item.SavedPrice is { } saved && !saved.AsksTheSameAs(item.Listing.Price)
                ? PublicMarketListingEndpointRouteBuilderExtensions.ToPriceResponse(saved)
                : null,
        };

    internal static async Task<IResult> ListEndedAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListEndedFavoritesUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<EndedFavorite>> result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        httpContext.Response.Headers.CacheControl = "no-store";

        return Results.Ok(new EndedFavoritesResponse(
            [.. result.Value.Select(ToEndedResponse)]));
    }

    private static EndedFavoriteResponse ToEndedResponse(EndedFavorite favorite) =>
        new(favorite.ListingId, favorite.Headline, favorite.Reason.ToString(), favorite.SavedAt);

    internal static async Task<IResult> ListNewsAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListFavoriteNewsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        FavoriteNews news = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken);

        httpContext.Response.Headers.CacheControl = "no-store";

        return Results.Ok(new FavoriteNewsResponse(
            [.. news.PriceChanges.Select(change => new FavoritePriceChangeResponse(
                change.ListingId,
                change.Headline,
                PublicMarketListingEndpointRouteBuilderExtensions.ToPriceResponse(change.SavedPrice),
                PublicMarketListingEndpointRouteBuilderExtensions.ToPriceResponse(change.Price)))],
            [.. news.Ended.Select(ToEndedResponse)]));
    }

    internal static async Task<IResult> GetStatusAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        GetListingFavoriteStatusUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParseListingId(listingId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(ListingFavoriteErrors.InvalidRequest, httpContext);

        Result<bool> result = await useCase.ExecuteAsync(parsed, actorAccessor.GetRequiredUserId(), cancellationToken);

        httpContext.Response.Headers.CacheControl = "no-store";

        return result.IsSuccess
            ? Results.Ok(new FavoriteStatusResponse(parsed, result.Value))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> AddAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        AddListingFavoriteUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParseListingId(listingId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(ListingFavoriteErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(parsed, actorAccessor.GetRequiredUserId(), cancellationToken);

        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> RemoveAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        RemoveListingFavoriteUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParseListingId(listingId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(ListingFavoriteErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(parsed, actorAccessor.GetRequiredUserId(), cancellationToken);

        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static bool TryParseListingId(string value, out Guid listingId) =>
        Guid.TryParse(value, out listingId) && listingId != Guid.Empty;

    private static bool TryParsePositive(string? value, int fallback, out int parsed)
    {
        if (string.IsNullOrEmpty(value))
        {
            parsed = fallback;
            return true;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed) && parsed > 0;
    }


    internal sealed record FavoriteStatusResponse(Guid ListingId, bool IsFavorite);

    internal sealed record FavoriteNewsResponse(FavoritePriceChangeResponse[] PriceChanges, EndedFavoriteResponse[] Ended);

    internal sealed record FavoritePriceChangeResponse(
        Guid ListingId,
        string Headline,
        PublicMarketListingEndpointRouteBuilderExtensions.PublicMarketListingPriceResponse SavedPrice,
        PublicMarketListingEndpointRouteBuilderExtensions.PublicMarketListingPriceResponse Price);

    internal sealed record EndedFavoritesResponse(EndedFavoriteResponse[] Items);

    internal sealed record EndedFavoriteResponse(Guid ListingId, string Headline, string Reason, DateTimeOffset SavedAt);
}
