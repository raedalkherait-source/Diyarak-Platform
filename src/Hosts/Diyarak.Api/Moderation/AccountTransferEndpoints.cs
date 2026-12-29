using Diyarak.Api.Market;
using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>Administrators give an account back to somebody who lost its number and every device (ADR-0270).</summary>
internal static class AccountTransferEndpoints
{
    internal static IEndpointRouteBuilder MapAccountTransferEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/moderation/transfers");
        group.RequireAuthorization(ModeratorManagementEndpoints.AdministratorPolicy);
        group.WithMetadata(MarketManagementEndpointMetadata.Instance);

        group.MapGet("/", ListAsync).WithTags("Moderation").WithSummary("List accounts that wait for another number").WithName("ListAccountTransfers");
        group.MapPost("/", StartAsync).WithTags("Moderation").WithSummary("Let another number open an account after a week").WithName("StartAccountTransfer");
        group.MapDelete("/{userId:guid}", StopAsync).WithTags("Moderation").WithSummary("Leave an account at its number").WithName("StopAccountTransfer");

        return endpoints;
    }

    internal static async Task<IResult> ListAsync(ListAccountTransfersUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new AccountTransferListResponse(await useCase.ExecuteAsync(cancellationToken)));
    }

    internal static async Task<IResult> StartAsync(
        StartAccountTransferRequest? request,
        IAuthenticatedActorAccessor actor,
        StartAccountTransferUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(
            request?.OldPhoneNumber, request?.NewPhoneNumber, request?.Reason, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> StopAsync(
        Guid userId,
        IAuthenticatedActorAccessor actor,
        StopAccountTransferUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal sealed record StartAccountTransferRequest(string? OldPhoneNumber, string? NewPhoneNumber, string? Reason);

    internal sealed record AccountTransferListResponse(IReadOnlyList<AccountTransferItem> Items);
}
