using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>What owners changed on published projects and contractor profiles, for moderators (ADR-0208).</summary>
internal static class ProfileChangeEndpoints
{
    internal static void MapProfileChangeEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/projects/{projectId}/accept-changes", (Guid projectId, ModerationEndpointRouteBuilderExtensions.AcceptChangesRequest? request, IAuthenticatedActorAccessor actor, AcceptProfileChangesUseCase useCase, HttpContext http, CancellationToken token) =>
            AcceptAsync(ModerationLogSubject.Project, projectId, request, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Leave a project as its agency changed it").WithName("AcceptProjectChanges");
        group.MapPost("/contractors/{contractorId}/accept-changes", (Guid contractorId, ModerationEndpointRouteBuilderExtensions.AcceptChangesRequest? request, IAuthenticatedActorAccessor actor, AcceptProfileChangesUseCase useCase, HttpContext http, CancellationToken token) =>
            AcceptAsync(ModerationLogSubject.Contractor, contractorId, request, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Leave a contractor as its owner changed it").WithName("AcceptContractorChanges");
    }

    private static async Task<IResult> AcceptAsync(
        ModerationLogSubject subject,
        Guid id,
        ModerationEndpointRouteBuilderExtensions.AcceptChangesRequest? request,
        IAuthenticatedActorAccessor actor,
        AcceptProfileChangesUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (request?.LastAt is not { } lastAt)
            return ErrorResultMapper.ToProblemResult(ModerationErrors.InvalidRequest, httpContext);

        // The database takes times in UTC only.
        Result result = await useCase.ExecuteAsync(subject, id, actor.GetRequiredUserId(), lastAt.ToUniversalTime(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static ProfileChangesResponse? ToResponse(ProfileChanges? changes) =>
        changes is null
            ? null
            : new(
                [.. Enum.GetValues<ProfileChange>().Where(what => what != ProfileChange.None && changes.What.HasFlag(what)).Select(what => what.ToString())],
                changes.PreviousName,
                changes.LastAt);

    internal sealed record ProfileChangesResponse(IReadOnlyList<string> What, string? PreviousName, DateTimeOffset LastAt);
}
