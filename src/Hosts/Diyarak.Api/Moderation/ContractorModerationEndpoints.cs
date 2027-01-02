using Diyarak.Api.Market;
using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.Contractors;

namespace Diyarak.Api.Moderation;

/// <summary>Reports on contractors, and what moderators do about them (ADR-0194).</summary>
internal static class ContractorModerationEndpoints
{
    /// <summary>Shares the per-client report limit with listings, reviews and contractors.</summary>
    internal static void MapContractorReportEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapPost("/api/market/public/contractors/{contractorId}/reports", ReportAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ReportPolicy)
            .WithTags("Moderation").WithSummary("Report a contractor").WithName("ReportContractor");

    internal static void MapContractorModerationEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/contractors/{contractorId}/photos/{photoId}/content", MarketContractorPhotoEndpoints.GetModeratorContentAsync).RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy).WithTags("Moderation").WithSummary("Get photo content of a contractor in any status").WithName("GetContractorPhotoContentForModeration");
        group.MapGet("/contractors", ListAsync).WithTags("Moderation").WithSummary("List waiting, reported, suspended or published contractors").WithName("ListContractorsForModeration");
        group.MapPost("/contractors/{contractorId}/approve", (Guid contractorId, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.Approve, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Publish a contractor that waited for review").WithName("ApproveContractor");
        group.MapPost("/contractors/{contractorId}/reject", (Guid contractorId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.Reject, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Refuse to publish a contractor that waited for review").WithName("RejectContractor");
        group.MapPost("/contractors/{contractorId}/suspend", (Guid contractorId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.Suspend, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Take a contractor down").WithName("SuspendContractor");
        group.MapPost("/contractors/{contractorId}/keep-suspended", (Guid contractorId, ModerationEndpointRouteBuilderExtensions.SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.KeepSuspended, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Keep a contractor down with a new reason").WithName("KeepContractorSuspended");
        group.MapPost("/contractors/{contractorId}/reinstate", (Guid contractorId, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.Reinstate, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Publish a contractor again").WithName("ReinstateContractor");
        group.MapPost("/contractors/{contractorId}/dismiss-reports", (Guid contractorId, IAuthenticatedActorAccessor actor, ModerateContractorUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(contractorId, ContractorModerationAction.DismissReports, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Dismiss reports on a contractor").WithName("DismissContractorReports");
    }

    private static async Task<IResult> ReportAsync(
        string contractorId,
        ModerationEndpointRouteBuilderExtensions.ReportRequest? request,
        ReportContractorUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(contractorId, out Guid parsedContractorId) ||
            request is null ||
            !Enum.TryParse(request.Reason, ignoreCase: false, out ContractorReportReason reason) ||
            !Enum.IsDefined(reason))
        {
            return ErrorResultMapper.ToProblemResult(ContractorModerationErrors.InvalidRequest, httpContext);
        }

        Result<Guid> result = await useCase.ExecuteAsync(parsedContractorId, reason, request.Comment, cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new ModerationEndpointRouteBuilderExtensions.ReportResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == ContractorModerationErrors.TooManyReports ? StatusCodes.Status429TooManyRequests : null);
    }

    private static async Task<IResult> ListAsync(
        ListContractorsForModerationUseCase useCase,
        IContractorPhotoCopyStore copies,
        HttpContext httpContext,
        CancellationToken cancellationToken,
        string show = nameof(ContractorModerationFilter.Reported),
        int page = 1)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Enum.TryParse(show, ignoreCase: true, out ContractorModerationFilter filter))
            return ErrorResultMapper.ToProblemResult(ContractorModerationErrors.InvalidRequest, httpContext);

        Result<ContractorModerationPage> result = await useCase.ExecuteAsync(filter, page, cancellationToken);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        Guid[] ids = [.. result.Value.Items.Select(item => item.Contractor.Id)];
        ILookup<Guid, ContractorPhotoCopy> samePhotos = (await copies.ListCopiesAsync(ids, cancellationToken)).ToLookup(copy => copy.ContractorId);
        ILookup<Guid, StoppedContractorPhoto> stopped = (await copies.ListStoppedAsync(ids, cancellationToken)).ToLookup(use => use.ContractorId);

        return Results.Ok(new ContractorsResponse(
            [.. result.Value.Items.Select(item => new ContractorResponse(
                item.Contractor.Id,
                item.Contractor.OwnerUserId,
                item.Contractor.Name,
                item.Contractor.Description,
                item.Contractor.Governorate,
                item.Contractor.District,
                item.Contractor.Specialty.ToString(),
                item.Contractor.Phone,
                item.Contractor.IsPublished,
                item.Contractor.SuspensionReason,
                item.Contractor.IsAwaitingApproval,
                item.Contractor.ReviewRequestedAt,
                item.Contractor.CreatedAt,
                ProfileChangeEndpoints.ToResponse(item.Contractor.Changes),
                item.PhotoIds,
                [.. samePhotos[item.Contractor.Id].Take(MaximumCopiesShown).Select(copy => new ContractorCopyResponse(copy.OtherId, copy.Name, copy.IsPublished, copy.Photos))],
                [.. stopped[item.Contractor.Id].Select(use => new ModerationEndpointRouteBuilderExtensions.StoppedPhotoResponse(use.StoppedUserId, use.StoppedEmail))],
                item.ReportCount,
                [.. item.LatestReports.Select(report => new ModerationEndpointRouteBuilderExtensions.ModerationReportResponse(
                    report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))]))],
            page,
            result.Value.HasMore));
    }

    private static async Task<IResult> ModerateAsync(
        Guid contractorId,
        ContractorModerationAction action,
        string? note,
        IAuthenticatedActorAccessor actor,
        ModerateContractorUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(contractorId, actor.GetRequiredUserId(), action, note, cancellationToken: cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private const int MaximumCopiesShown = 10;

    /// <summary>Another contractor with the same photos (ADR-0327).</summary>
    private sealed record ContractorCopyResponse(Guid ContractorId, string Name, bool IsPublished, int Photos);

    private sealed record ContractorResponse(
        Guid ContractorId,
        Guid OwnerUserId,
        string Name,
        string? Description,
        string Governorate,
        string? District,
        string Specialty,
        string Phone,
        bool IsPublished,
        string? SuspensionReason,
        bool IsAwaitingApproval,
        DateTimeOffset? ReviewRequestedAt,
        DateTimeOffset CreatedAt,
        ProfileChangeEndpoints.ProfileChangesResponse? Changes,
        IReadOnlyList<Guid> PhotoIds,
        IReadOnlyList<ContractorCopyResponse> PhotoCopies,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.StoppedPhotoResponse> StoppedPhotos,
        int ReportCount,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.ModerationReportResponse> Reports);

    private sealed record ContractorsResponse(IReadOnlyList<ContractorResponse> Items, int Page, bool HasMore);
}
