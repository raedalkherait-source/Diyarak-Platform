using System.Globalization;
using Diyarak.Market.Application.Accounts;
using Microsoft.AspNetCore.OutputCaching;

namespace Diyarak.Api.Market;

/// <summary>The signed-in user's own account.</summary>
public static class MarketAccountEndpointRouteBuilderExtensions
{
    internal const string AccountPath = "/api/account";
    internal const string ExportPath = "/api/account/export";

    public static IEndpointRouteBuilder MapMarketAccountEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapDelete(AccountPath, DeleteAsync)
            .RequireMappedUserManagement()
            .WithTags("Account")
            .WithSummary("Permanently delete the signed-in account and its data")
            .WithName("DeleteAccount");

        endpoints
            .MapGet(ExportPath, ExportAsync)
            .RequireMappedUserManagement()
            .WithTags("Account")
            .WithSummary("Download a copy of everything stored about the signed-in account")
            .WithName("ExportAccountData");

        return endpoints;
    }

    internal static async Task<IResult> DeleteAsync(
        IAuthenticatedActorAccessor actorAccessor,
        DeleteAccountUseCase useCase,
        IOutputCacheStore cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        // The reviews the user wrote disappear from public pages at once, like the rest.
        await cache.EvictByTagAsync(MarketReviewEndpointRouteBuilderExtensions.CacheTag, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> ExportAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ExportAccountDataUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result<AccountDataExport> result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        string day = result.Value.GeneratedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        httpContext.Response.Headers.ContentDisposition = $"attachment; filename=\"diyarak-data-{day}.json\"";

        return Results.Ok(result.Value);
    }
}
