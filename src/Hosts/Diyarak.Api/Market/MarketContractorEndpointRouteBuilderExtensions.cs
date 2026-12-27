using Diyarak.Market.Application.Contractors;

namespace Diyarak.Api.Market;

public static class MarketContractorEndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapMarketContractorEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet("/api/market/public/contractors", ListPublicAsync).AllowAnonymous().WithTags("Contractors").WithSummary("List public contractors").WithName("ListPublicContractors");
        endpoints.MapGet("/api/market/public/contractors/{contractorId}", GetPublicAsync).AllowAnonymous().WithTags("Contractors").WithSummary("Get a published contractor profile").WithName("GetPublicContractor");

        endpoints.MapGet("/api/market/contractor", GetMineAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Get my contractor profile").WithName("GetMyContractor");
        endpoints.MapPost("/api/market/contractor", CreateAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Create a contractor profile").WithName("CreateContractor");
        endpoints.MapPut("/api/market/contractor/{contractorId}", UpdateAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Update a contractor profile").WithName("UpdateContractor");
        endpoints.MapPut("/api/market/contractor/{contractorId}/publish", TogglePublishAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Publish or unpublish a contractor").WithName("ToggleContractorPublish");
        endpoints.MapPost("/api/market/contractor/{contractorId}/review-request", RequestReviewAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Ask moderators to look at a suspended profile again").WithName("RequestContractorReview");
        endpoints.MapDelete("/api/market/contractor/{contractorId}", DeleteAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Delete a contractor profile").WithName("DeleteContractor");

        return endpoints;
    }

    internal static async Task<IResult> ListPublicAsync(
        int? page,
        string? governorate,
        string? specialty,
        ListPublicContractorsUseCase useCase,
        CancellationToken cancellationToken)
    {
        // The portal sends the specialty name ("Plumbing"); its number is accepted too. An unknown
        // specialty lists every contractor rather than failing.
        ContractorSpecialty? parsedSpecialty =
            Enum.TryParse(specialty, ignoreCase: true, out ContractorSpecialty value) && Enum.IsDefined(value)
                ? value
                : null;

        var result = await useCase.ExecuteAsync(page ?? 1, governorate, parsedSpecialty, cancellationToken);
        if (!result.IsSuccess) return Results.Problem(statusCode: 500);

        const int pageSize = 20;
        var items = result.Value;
        bool hasMore = items.Count > pageSize;
        var pageItems = hasMore ? items.Take(pageSize).ToArray() : items;

        return Results.Ok(new
        {
            items = pageItems.Select(ToPublicResponse).ToArray(),
            hasMore,
        });
    }

    internal static async Task<IResult> GetPublicAsync(
        string contractorId,
        HttpContext httpContext,
        GetPublicContractorUseCase useCase,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(contractorId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(ContractorErrors.NotFound, httpContext);

        var result = await useCase.ExecuteAsync(parsed, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(ToPublicResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> GetMineAsync(
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        GetMyContractorUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Ok(ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> CreateAsync(
        CreateContractorRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        CreateContractorUseCase useCase,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ContractorSpecialty>(request.Specialty, ignoreCase: true, out var specialty))
            return Results.BadRequest(new { error = "Invalid specialty." });

        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var command = new SaveContractorCommand(
            request.Name, request.Description,
            request.Governorate, request.District,
            specialty, request.Phone);

        var result = await useCase.ExecuteAsync(actorUserId, command, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Created($"/api/market/contractor/{result.Value.Id}", ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid contractorId,
        UpdateContractorRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        UpdateContractorUseCase useCase,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ContractorSpecialty>(request.Specialty, ignoreCase: true, out var specialty))
            return Results.BadRequest(new { error = "Invalid specialty." });

        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var command = new SaveContractorCommand(
            request.Name, request.Description,
            request.Governorate, request.District,
            specialty, request.Phone);

        var result = await useCase.ExecuteAsync(actorUserId, contractorId, request.Version, command, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Ok(ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> TogglePublishAsync(
        Guid contractorId,
        ToggleContractorPublishRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        ToggleContractorPublishUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, contractorId, request.Version, request.Publish, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Ok(ToManagementResponse(result.Value));
    }

    internal static async Task<IResult> RequestReviewAsync(
        Guid contractorId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        RequestContractorReviewUseCase useCase,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), contractorId, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid contractorId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        DeleteContractorUseCase useCase,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, contractorId, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.NoContent();
    }

    private static object ToPublicResponse(Contractor c) => new
    {
        id = c.Id,
        name = c.Name,
        description = c.Description,
        governorate = c.Governorate,
        district = c.District,
        specialty = c.Specialty.ToString(),
        phone = c.Phone,
    };

    private static object ToManagementResponse(Contractor c) => new
    {
        id = c.Id,
        name = c.Name,
        description = c.Description,
        governorate = c.Governorate,
        district = c.District,
        specialty = c.Specialty.ToString(),
        phone = c.Phone,
        isPublished = c.IsPublished,
        suspensionReason = c.SuspensionReason,
        reviewRequestedAt = c.ReviewRequestedAt,
        version = c.Version,
    };


    internal sealed record CreateContractorRequest(
        string Name,
        string? Description,
        string Governorate,
        string? District,
        string Specialty,
        string Phone);

    internal sealed record UpdateContractorRequest(
        string Name,
        string? Description,
        string Governorate,
        string? District,
        string Specialty,
        string Phone,
        long Version);

    internal sealed record ToggleContractorPublishRequest(long Version, bool Publish);
}
