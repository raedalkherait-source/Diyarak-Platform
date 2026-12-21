using Diyarak.Market.Application.Accounts;

namespace Diyarak.Api.Market;

/// <summary>The signed-in user's own account.</summary>
public static class MarketAccountEndpointRouteBuilderExtensions
{
    internal const string AccountPath = "/api/account";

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

        return endpoints;
    }

    internal static async Task<IResult> DeleteAsync(
        IAuthenticatedActorAccessor actorAccessor,
        DeleteAccountUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken);

        return result.IsSuccess
            ? Results.NoContent()
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }
}
