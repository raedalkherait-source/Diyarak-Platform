using Diyarak.Api.Authentication.Phone;
using Diyarak.Api.RateLimiting;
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
        endpoints.MapPost("/api/market/contractor/{contractorId}/phone-code", SendPhoneCodeAsync).RequireMappedUserManagement().RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpPolicy).WithTags("Contractors").WithSummary("Send a code to the number on my profile").WithName("SendContractorPhoneCode");
        endpoints.MapPost("/api/market/contractor/{contractorId}/phone-confirmation", ConfirmPhoneAsync).RequireMappedUserManagement().RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.OtpVerifyPolicy).WithTags("Contractors").WithSummary("Confirm the number on my profile with the code").WithName("ConfirmContractorPhone");
        endpoints.MapDelete("/api/market/contractor/{contractorId}", DeleteAsync).RequireMappedUserManagement().WithTags("Contractors").WithSummary("Delete a contractor profile").WithName("DeleteContractor");

        endpoints.MapMarketContractorPhotoEndpoints();

        return endpoints;
    }

    internal static async Task<IResult> ListPublicAsync(
        int? page,
        string? governorate,
        string? specialty,
        string? q,
        HttpContext httpContext,
        ListPublicContractorsUseCase useCase,
        CancellationToken cancellationToken)
    {
        // The portal sends the specialty name ("Plumbing"); its number is accepted too. An unknown
        // specialty lists every contractor rather than failing.
        ContractorSpecialty? parsedSpecialty =
            Enum.TryParse(specialty, ignoreCase: true, out ContractorSpecialty value) && Enum.IsDefined(value)
                ? value
                : null;

        Result<PublicContractorPage> result = await useCase.ExecuteAsync(page ?? 1, governorate, parsedSpecialty, q, cancellationToken);
        return result.IsSuccess
            ? Results.Ok(new
            {
                items = result.Value.Items.Select(item => new
                {
                    id = item.Contractor.Id,
                    name = item.Contractor.Name,
                    description = item.Contractor.Description,
                    governorate = item.Contractor.Governorate,
                    district = item.Contractor.District,
                    specialty = item.Contractor.Specialty.ToString(),
                    phone = item.Contractor.Phone,
                    photos = item.Photos.Select(MarketContractorPhotoEndpoints.ToPublicResponse),
                    averageRating = item.AverageRating,
                    reviewCount = item.ReviewCount,
                }).ToArray(),
                hasMore = result.Value.HasMore,
            })
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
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
        IPublisherPhoneLookup phones,
        ContractorReviewPolicy review,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Ok(await ToManagementResponseAsync(result.Value, phones, review, cancellationToken));
    }

    internal static async Task<IResult> CreateAsync(
        CreateContractorRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        CreateContractorUseCase useCase,
        IPublisherPhoneLookup phones,
        ContractorReviewPolicy review,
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
        return Results.Created($"/api/market/contractor/{result.Value.Id}", await ToManagementResponseAsync(result.Value, phones, review, cancellationToken));
    }

    internal static async Task<IResult> UpdateAsync(
        Guid contractorId,
        UpdateContractorRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        UpdateContractorUseCase useCase,
        IPublisherPhoneLookup phones,
        ContractorReviewPolicy review,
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
        return Results.Ok(await ToManagementResponseAsync(result.Value, phones, review, cancellationToken));
    }

    internal static async Task<IResult> TogglePublishAsync(
        Guid contractorId,
        ToggleContractorPublishRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        ToggleContractorPublishUseCase useCase,
        IPublisherPhoneLookup phones,
        ContractorReviewPolicy review,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, contractorId, request.Version, request.Publish, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        return Results.Ok(await ToManagementResponseAsync(result.Value, phones, review, cancellationToken));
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

    internal static async Task<IResult> SendPhoneCodeAsync(
        Guid contractorId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        SendContractorPhoneCodeUseCase useCase,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), contractorId, cancellationToken);
        return result.IsSuccess ? Results.Accepted() : PhoneAuthenticationEndpointRouteBuilderExtensions.ToProblem(result.Error, httpContext);
    }

    internal static async Task<IResult> ConfirmPhoneAsync(
        Guid contractorId,
        ConfirmContractorPhoneRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        ConfirmContractorPhoneUseCase useCase,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), contractorId, request.Code, cancellationToken);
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

    private static object ToPublicResponse(PublicContractorItem item) => new
    {
        id = item.Contractor.Id,
        name = item.Contractor.Name,
        description = item.Contractor.Description,
        governorate = item.Contractor.Governorate,
        district = item.Contractor.District,
        specialty = item.Contractor.Specialty.ToString(),
        phone = item.Contractor.Phone,
        photos = item.Photos.Select(MarketContractorPhotoEndpoints.ToPublicResponse),
    };

    private static async Task<object> ToManagementResponseAsync(
        Contractor c, IPublisherPhoneLookup phones, ContractorReviewPolicy review, CancellationToken cancellationToken) => new
        {
            id = c.Id,
            name = c.Name,
            description = c.Description,
            governorate = c.Governorate,
            district = c.District,
            specialty = c.Specialty.ToString(),
            phone = c.Phone,
            isPhoneConfirmed = await ContractorPhone.IsConfirmedAsync(c, phones, cancellationToken),
            isPublished = c.IsPublished,
            suspensionReason = c.SuspensionReason,
            isAwaitingApproval = c.IsAwaitingApproval,
            rejectionReason = c.RejectionReason,
            needsReview = review.RequiresReview(c),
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

    internal sealed record ConfirmContractorPhoneRequest(string? Code);

    internal sealed record ToggleContractorPublishRequest(long Version, bool Publish);
}
