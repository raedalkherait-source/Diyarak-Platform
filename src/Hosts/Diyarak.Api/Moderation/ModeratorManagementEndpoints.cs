using Diyarak.Api.Market;
using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>Administrators add and remove moderators from the panel (ADR-0107).</summary>
internal static class ModeratorManagementEndpoints
{
    internal const string AdministratorPolicy = "moderation-administrator";

    internal static IEndpointRouteBuilder MapModeratorManagementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/moderation/moderators");
        group.RequireAuthorization(AdministratorPolicy);
        group.WithMetadata(MarketManagementEndpointMetadata.Instance);

        group.MapGet("/", ListAsync).WithTags("Moderation").WithSummary("List moderators").WithName("ListModerators");
        group.MapPost("/", AddAsync).WithTags("Moderation").WithSummary("Make the account of a phone number a moderator").WithName("AddModerator");
        group.MapDelete("/{userId}", RemoveAsync).WithTags("Moderation").WithSummary("End a moderator's role").WithName("RemoveModerator");

        return endpoints;
    }

    internal static async Task<IResult> ListAsync(
        ListModeratorsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        ModeratorList list = await useCase.ExecuteAsync(cancellationToken);
        return Results.Ok(new ModeratorListResponse(
            list.Configured,
            [.. list.Added.Select(item => new ModeratorResponse(item.Moderator.UserId, item.PhoneNumber, item.Moderator.AddedAt))]));
    }

    internal static async Task<IResult> AddAsync(
        AddModeratorRequest? request,
        IAuthenticatedActorAccessor actor,
        AddModeratorUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result<Guid> result = await useCase.ExecuteAsync(request?.PhoneNumber, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> RemoveAsync(
        string userId,
        IAuthenticatedActorAccessor actor,
        RemoveModeratorUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(userId, out Guid moderatorUserId))
            return ErrorResultMapper.ToProblemResult(ModeratorErrors.NotFound, httpContext);

        Result result = await useCase.ExecuteAsync(moderatorUserId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal sealed record AddModeratorRequest(string? PhoneNumber);

    internal sealed record ModeratorResponse(Guid UserId, string? PhoneNumber, DateTimeOffset AddedAt);

    internal sealed record ModeratorListResponse(IReadOnlyList<string> Configured, IReadOnlyList<ModeratorResponse> Added);
}
