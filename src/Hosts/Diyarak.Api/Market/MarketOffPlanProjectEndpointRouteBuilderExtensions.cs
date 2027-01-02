using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Statistics;

namespace Diyarak.Api.Market;

public static class MarketOffPlanProjectEndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapMarketOffPlanProjectEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet("/api/market/public/offplan", ListPublicAsync).AllowAnonymous().WithTags("Off-Plan Projects").WithSummary("List public off-plan projects").WithName("ListPublicOffPlanProjects");
        endpoints.MapGet("/api/market/public/offplan/{projectId}", GetPublicAsync).AllowAnonymous().WithTags("Off-Plan Projects").WithSummary("Get a public off-plan project").WithName("GetPublicOffPlanProject");
        endpoints
            .MapGet("/api/market/public/offplan/{projectId}/contact", GetContactAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ContactPolicy)
            .WithTags("Off-Plan Projects").WithSummary("Get contact details of an off-plan project").WithName("GetOffPlanProjectContact");

        endpoints.MapMarketProjectPhotoEndpoints();

        endpoints.MapGet("/api/market/offplan", ListMineAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("List my off-plan projects").WithName("ListMyOffPlanProjects");
        endpoints.MapPost("/api/market/offplan", CreateAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("Create an off-plan project").WithName("CreateOffPlanProject");
        endpoints.MapPut("/api/market/offplan/{projectId}", UpdateAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("Update an off-plan project").WithName("UpdateOffPlanProject");
        endpoints.MapPut("/api/market/offplan/{projectId}/publish", TogglePublishAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("Publish or unpublish a project").WithName("ToggleOffPlanProjectPublish");
        endpoints.MapPost("/api/market/offplan/{projectId}/review-request", RequestReviewAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("Ask moderators to look at a suspended project again").WithName("RequestOffPlanProjectReview");
        endpoints.MapDelete("/api/market/offplan/{projectId}", DeleteAsync).RequireMappedUserManagement().WithTags("Off-Plan Projects").WithSummary("Delete an off-plan project").WithName("DeleteOffPlanProject");

        return endpoints;
    }

    internal static async Task<IResult> ListPublicAsync(
        HttpContext httpContext,
        int? page,
        string? governorate,
        Guid? agencyId,
        ListPublicOffPlanProjectsUseCase useCase,
        CancellationToken cancellationToken)
    {
        Result<PublicOffPlanProjectPage> result = await useCase.ExecuteAsync(
            page ?? 1, governorate, agencyId, cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new
        {
            items = result.Value.Items.Select(item => ToPublicResponse(item)),
            hasMore = result.Value.HasMore
        });
    }

    internal static async Task<IResult> GetPublicAsync(
        Guid projectId,
        HttpContext httpContext,
        GetPublicOffPlanProjectUseCase useCase,
        CancellationToken cancellationToken)
    {
        Result<PublicOffPlanProjectItem> result = await useCase.ExecuteAsync(projectId, cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(ToPublicResponse(result.Value));
    }

    internal static async Task<IResult> GetContactAsync(
        Guid projectId,
        HttpContext httpContext,
        GetOffPlanProjectContactUseCase useCase,
        CancellationToken cancellationToken)
    {
        PublicListingContactEndpointRouteBuilderExtensions.KeepPrivate(httpContext);

        Result<PhoneNumber> result = await useCase.ExecuteAsync(projectId, await httpContext.FindVisitorUserIdAsync(), cancellationToken);

        return result.IsSuccess
            ? Results.Ok(PublicListingContactEndpointRouteBuilderExtensions.ToResponse(result.Value, allowCalls: true, allowWhatsApp: true))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> ListMineAsync(
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        ListMyOffPlanProjectsUseCase useCase,
        NumberRequestCounter requests,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        Result<IReadOnlyList<MyOffPlanProject>> result = await useCase.ExecuteAsync(actorUserId, cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        IReadOnlyDictionary<Guid, int> asked = await requests.SumAsync([.. result.Value.Select(item => item.Project.Id)], cancellationToken);
        return Results.Ok(new { items = result.Value.Select(item => ToManagementResponse(item.Project, item.NeedsReview, item.Photos.Count, asked.GetValueOrDefault(item.Project.Id))) });
    }

    internal static async Task<IResult> CreateAsync(
        CreateProjectRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        CreateOffPlanProjectUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        Result<OffPlanProject> result = await useCase.ExecuteAsync(
            actorUserId,
            new SaveOffPlanProjectCommand(
                request.Name,
                request.Description,
                request.Governorate,
                request.District,
                request.ConstructionStatus,
                request.TotalUnits,
                request.MinPriceUsd,
                request.MaxPriceUsd,
                request.ExpectedCompletion),
            request.ProjectId,
            cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Created($"/api/market/offplan/{result.Value.Id}", ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid projectId,
        UpdateProjectRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        UpdateOffPlanProjectUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        Result<OffPlanProject> result = await useCase.ExecuteAsync(
            actorUserId,
            projectId,
            request.ExpectedVersion,
            new SaveOffPlanProjectCommand(
                request.Name,
                request.Description,
                request.Governorate,
                request.District,
                request.ConstructionStatus,
                request.TotalUnits,
                request.MinPriceUsd,
                request.MaxPriceUsd,
                request.ExpectedCompletion),
            cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> TogglePublishAsync(
        Guid projectId,
        TogglePublishRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        PublishOffPlanProjectUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        Result<OffPlanProject> result = await useCase.ExecuteAsync(
            actorUserId, projectId, request.ExpectedVersion, request.Publish, cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> RequestReviewAsync(
        Guid projectId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        RequestProjectReviewUseCase useCase,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), projectId, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        DeleteOffPlanProjectUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        Result deleteResult = await useCase.ExecuteAsync(actorUserId, projectId, cancellationToken);

        if (!deleteResult.IsSuccess)
            return ErrorResultMapper.ToProblemResult(deleteResult.Error, httpContext);

        return Results.NoContent();
    }

    private static object ToPublicResponse(PublicOffPlanProjectItem item) => new
    {
        id = item.Project.Id,
        name = item.Project.Name,
        description = item.Project.Description,
        governorate = item.Project.Governorate,
        district = item.Project.District,
        constructionStatus = item.Project.ConstructionStatus.ToString(),
        totalUnits = item.Project.TotalUnits,
        minPriceUsd = item.Project.MinPriceUsd,
        maxPriceUsd = item.Project.MaxPriceUsd,
        expectedCompletion = item.Project.ExpectedCompletion?.ToString("yyyy-MM-dd"),
        photos = item.Photos.Select(MarketProjectPhotoEndpoints.ToPublicResponse),
        agency = new
        {
            id = item.Agency.Id,
            name = item.Agency.Name,
            isVerified = item.Agency.IsVerified,
        },
    };

    private static object ToManagementResponse(OffPlanProject project, bool? needsReview = null, int? photoCount = null, int? numberRequests = null) => new
    {
        id = project.Id,
        version = project.Version,
        name = project.Name,
        description = project.Description,
        governorate = project.Governorate,
        district = project.District,
        constructionStatus = project.ConstructionStatus.ToString(),
        totalUnits = project.TotalUnits,
        minPriceUsd = project.MinPriceUsd,
        maxPriceUsd = project.MaxPriceUsd,
        expectedCompletion = project.ExpectedCompletion?.ToString("yyyy-MM-dd"),
        isPublished = project.IsPublished,
        suspensionReason = project.SuspensionReason,
        reviewRequestedAt = project.ReviewRequestedAt,
        isAwaitingApproval = project.IsAwaitingApproval,
        rejectionReason = project.RejectionReason,
        needsReview,
        photoCount,
        numberRequests,
        createdAt = project.CreatedAt,
    };


    internal sealed record CreateProjectRequest(
        string Name,
        string? Description,
        string Governorate,
        string District,
        ConstructionStatus ConstructionStatus,
        int TotalUnits,
        decimal? MinPriceUsd,
        decimal? MaxPriceUsd,
        DateOnly? ExpectedCompletion,
        Guid? ProjectId = null);

    internal sealed record UpdateProjectRequest(
        long ExpectedVersion,
        string Name,
        string? Description,
        string Governorate,
        string District,
        ConstructionStatus ConstructionStatus,
        int TotalUnits,
        decimal? MinPriceUsd,
        decimal? MaxPriceUsd,
        DateOnly? ExpectedCompletion);

    internal sealed record TogglePublishRequest(long ExpectedVersion, bool Publish);
}
