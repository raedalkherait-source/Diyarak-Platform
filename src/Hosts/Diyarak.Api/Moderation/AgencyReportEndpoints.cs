using Diyarak.Api.Market;
using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.Agencies;

namespace Diyarak.Api.Moderation;

/// <summary>Reports on agencies, and what moderators do about them (ADR-0196).</summary>
internal static class AgencyReportEndpoints
{
    /// <summary>Shares the per-client report limit with listings, reviews, projects and profiles.</summary>
    internal static void MapAgencyReportEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapPost("/api/market/public/agencies/{agencyId}/reports", ReportAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ReportPolicy)
            .WithTags("Moderation").WithSummary("Report an agency").WithName("ReportAgency");

    internal static void MapAgencyReportEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/agency-reports", ListAsync).WithTags("Moderation").WithSummary("List waiting, reported or suspended agencies").WithName("ListReportedAgencies");
        group.MapPost("/agencies/{agencyId}/approve", (Guid agencyId, IAuthenticatedActorAccessor actor, ModerateAgencyUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(agencyId, AgencyModerationAction.Approve, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Agree with the new name of an agency").WithName("ApproveAgency");
        group.MapPost("/agencies/{agencyId}/suspend", (Guid agencyId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateAgencyUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(agencyId, AgencyModerationAction.Suspend, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Take an agency down").WithName("SuspendAgency");
        group.MapPost("/agencies/{agencyId}/keep-suspended", (Guid agencyId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateAgencyUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(agencyId, AgencyModerationAction.KeepSuspended, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Keep an agency down with a new reason").WithName("KeepAgencySuspended");
        group.MapPost("/agencies/{agencyId}/reinstate", (Guid agencyId, IAuthenticatedActorAccessor actor, ModerateAgencyUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(agencyId, AgencyModerationAction.Reinstate, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Show an agency again").WithName("ReinstateAgency");
        group.MapPost("/agencies/{agencyId}/dismiss-reports", (Guid agencyId, IAuthenticatedActorAccessor actor, ModerateAgencyUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(agencyId, AgencyModerationAction.DismissReports, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Dismiss reports on an agency").WithName("DismissAgencyReports");
    }

    private static async Task<IResult> ReportAsync(
        string agencyId,
        ModerationEndpointRouteBuilderExtensions.ReportRequest? request,
        ReportAgencyUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(agencyId, out Guid parsedAgencyId) ||
            request is null ||
            !Enum.TryParse(request.Reason, ignoreCase: false, out AgencyReportReason reason) ||
            !Enum.IsDefined(reason))
        {
            return ErrorResultMapper.ToProblemResult(AgencyReportErrors.InvalidRequest, httpContext);
        }

        Result<Guid> result = await useCase.ExecuteAsync(parsedAgencyId, reason, request.Comment, cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new ModerationEndpointRouteBuilderExtensions.ReportResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == AgencyReportErrors.TooManyReports ? StatusCodes.Status429TooManyRequests : null);
    }

    private static async Task<IResult> ListAsync(
        ListReportedAgenciesUseCase useCase,
        FindAgencyNamesakesUseCase namesakes,
        HttpContext httpContext,
        CancellationToken cancellationToken,
        string show = nameof(AgencyModerationFilter.Reported),
        int page = 1)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Enum.TryParse(show, ignoreCase: true, out AgencyModerationFilter filter))
            return ErrorResultMapper.ToProblemResult(AgencyReportErrors.InvalidRequest, httpContext);

        Result<ReportedAgencyPage> result = await useCase.ExecuteAsync(filter, page, cancellationToken);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new AgenciesResponse(
            [.. result.Value.Items.Select(item => new AgencyResponse(
                item.Agency.Id,
                item.Agency.Name,
                item.Agency.Description,
                item.Agency.Governorate,
                item.Agency.City,
                item.Agency.SuspensionReason,
                item.Agency.ReviewRequestedAt,
                item.ReportCount,
                [.. item.LatestReports.Select(report => new ModerationEndpointRouteBuilderExtensions.ModerationReportResponse(
                    report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))]))],
            page,
            result.Value.HasMore,
            MarketAgencyEndpointRouteBuilderExtensions.ToResponse(
                await namesakes.ExecuteAsync([.. result.Value.Items.Select(item => item.Agency)], cancellationToken))));
    }

    private static async Task<IResult> ModerateAsync(
        Guid agencyId,
        AgencyModerationAction action,
        string? note,
        IAuthenticatedActorAccessor actor,
        ModerateAgencyUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(agencyId, actor.GetRequiredUserId(), action, note, cancellationToken: cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private sealed record AgencyResponse(
        Guid AgencyId,
        string Name,
        string? Description,
        string? Governorate,
        string City,
        string? SuspensionReason,
        DateTimeOffset? ReviewRequestedAt,
        int ReportCount,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.ModerationReportResponse> Reports);

    private sealed record AgenciesResponse(
        IReadOnlyList<AgencyResponse> Items,
        int Page,
        bool HasMore,
        IReadOnlyDictionary<Guid, IReadOnlyList<MarketAgencyEndpointRouteBuilderExtensions.NamesakeResponse>> Namesakes);
}
