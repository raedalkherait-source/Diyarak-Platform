using Diyarak.Api.Market;
using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;

namespace Diyarak.Api.Moderation;

/// <summary>Reports on off-plan projects, and what moderators do about them (ADR-0191).</summary>
internal static class ProjectModerationEndpoints
{
    /// <summary>Shares the per-client report limit with listings and reviews.</summary>
    internal static void MapProjectReportEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapPost("/api/market/public/offplan/{projectId}/reports", ReportAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ReportPolicy)
            .WithTags("Moderation").WithSummary("Report an off-plan project").WithName("ReportProject");

    internal static void MapProjectModerationEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/projects/{projectId}/photos/{photoId}/content", MarketProjectPhotoEndpoints.GetModeratorContentAsync).RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy).WithTags("Moderation").WithSummary("Get photo content of a project in any status").WithName("GetProjectPhotoContentForModeration");
        group.MapGet("/projects", ListAsync).WithTags("Moderation").WithSummary("List reported, suspended or published projects").WithName("ListProjectsForModeration");
        group.MapPost("/projects/{projectId}/approve", (Guid projectId, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.Approve, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Publish a project that waited for review").WithName("ApproveProject");
        group.MapPost("/projects/{projectId}/reject", (Guid projectId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.Reject, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Refuse to publish a project that waited for review").WithName("RejectProject");
        group.MapPost("/projects/{projectId}/suspend", (Guid projectId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.Suspend, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Take a project down").WithName("SuspendProject");
        group.MapPost("/projects/{projectId}/keep-suspended", (Guid projectId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.KeepSuspended, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Keep a project down with a new reason").WithName("KeepProjectSuspended");
        group.MapPost("/projects/{projectId}/reinstate", (Guid projectId, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.Reinstate, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Publish a project again").WithName("ReinstateProject");
        group.MapPost("/projects/{projectId}/dismiss-reports", (Guid projectId, IAuthenticatedActorAccessor actor, ModerateProjectUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(projectId, ProjectModerationAction.DismissReports, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Dismiss reports on a project").WithName("DismissProjectReports");
    }

    private static async Task<IResult> ReportAsync(
        string projectId,
        ModerationEndpointRouteBuilderExtensions.ReportRequest? request,
        ReportProjectUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(projectId, out Guid parsedProjectId) ||
            request is null ||
            !Enum.TryParse(request.Reason, ignoreCase: false, out ProjectReportReason reason) ||
            !Enum.IsDefined(reason))
        {
            return ErrorResultMapper.ToProblemResult(ProjectModerationErrors.InvalidRequest, httpContext);
        }

        Result<Guid> result = await useCase.ExecuteAsync(parsedProjectId, reason, request.Comment, cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new ModerationEndpointRouteBuilderExtensions.ReportResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == ProjectModerationErrors.TooManyReports ? StatusCodes.Status429TooManyRequests : null);
    }

    private static async Task<IResult> ListAsync(
        ListProjectsForModerationUseCase useCase,
        IProjectPhotoCopyStore copies,
        HttpContext httpContext,
        CancellationToken cancellationToken,
        string show = nameof(ProjectModerationFilter.Reported),
        int page = 1)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Enum.TryParse(show, ignoreCase: true, out ProjectModerationFilter filter))
            return ErrorResultMapper.ToProblemResult(ProjectModerationErrors.InvalidRequest, httpContext);

        Result<ProjectModerationPage> result = await useCase.ExecuteAsync(filter, page, cancellationToken);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        PagePhotoCopyResponses photos = await PagePhotoCopyResponses.ReadAsync(copies, result.Value.Items.Select(item => item.Project.Id), cancellationToken);

        return Results.Ok(new ProjectsResponse(
            [.. result.Value.Items.Select(item => new ProjectResponse(
                item.Project.Id,
                item.Project.Name,
                item.Project.Description,
                item.Project.Governorate,
                item.Project.District,
                item.Project.AgencyId,
                item.AgencyName,
                item.Project.IsPublished,
                item.Project.SuspensionReason,
                item.Project.ReviewRequestedAt,
                item.Project.IsAwaitingApproval,
                item.Project.CreatedAt,
                ProfileChangeEndpoints.ToResponse(item.Project.Changes),
                item.PhotoIds,
                photos.CopiesOf(item.Project.Id),
                photos.StoppedOf(item.Project.Id),
                item.ReportCount,
                [.. item.LatestReports.Select(report => new ModerationEndpointRouteBuilderExtensions.ModerationReportResponse(
                    report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))]))],
            page,
            result.Value.HasMore));
    }

    private static async Task<IResult> ModerateAsync(
        Guid projectId,
        ProjectModerationAction action,
        string? note,
        IAuthenticatedActorAccessor actor,
        ModerateProjectUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(projectId, actor.GetRequiredUserId(), action, note, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private sealed record ProjectResponse(
        Guid ProjectId,
        string Name,
        string? Description,
        string Governorate,
        string District,
        Guid AgencyId,
        string AgencyName,
        bool IsPublished,
        string? SuspensionReason,
        DateTimeOffset? ReviewRequestedAt,
        bool IsAwaitingApproval,
        DateTimeOffset CreatedAt,
        ProfileChangeEndpoints.ProfileChangesResponse? Changes,
        IReadOnlyList<Guid> PhotoIds,
        IReadOnlyList<PagePhotoCopyResponses.PageCopyResponse> PhotoCopies,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.StoppedPhotoResponse> StoppedPhotos,
        int ReportCount,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.ModerationReportResponse> Reports);

    private sealed record ProjectsResponse(IReadOnlyList<ProjectResponse> Items, int Page, bool HasMore);
}
