using System.Globalization;
using Diyarak.Api.Moderation;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using AgencyPackage = Diyarak.Market.Company.AgencyPackage;

namespace Diyarak.Api.Market;

/// <summary>Agency profiles, their public pages and moderator verification (ADR-0068).</summary>
public static class MarketAgencyEndpointRouteBuilderExtensions
{
    /// <summary>The directory of agencies and their public pages, mapped regardless of authentication.</summary>
    public static IEndpointRouteBuilder MapPublicAgencyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGet("/api/market/public/agencies", ListPublicAsync).AllowAnonymous().WithTags("Agencies").WithSummary("List agencies that visitors can find").WithName("ListPublicAgencies");
        endpoints.MapGet("/api/market/public/agencies/{agencyId}", GetPublicAsync).AllowAnonymous().WithTags("Agencies").WithSummary("Get a public agency profile").WithName("GetPublicAgency");
        return endpoints;
    }

    public static IEndpointRouteBuilder MapMarketAgencyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet("/api/market/agency", GetMineAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Get my agency").WithName("GetMyAgency");
        endpoints.MapPut("/api/market/agency", SaveMineAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Create or update my agency").WithName("SaveMyAgency");
        endpoints.MapDelete("/api/market/agency", CloseMineAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Permanently close my agency").WithName("CloseMyAgency");
        endpoints.MapPost("/api/market/agency/verification", RequestVerificationAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Request agency verification").WithName("RequestAgencyVerification");
        endpoints.MapPost("/api/market/agency/review-request", RequestReviewAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Ask moderators to look at my suspended agency again").WithName("RequestAgencyReview");

        RouteGroupBuilder moderation = endpoints.MapGroup("/api/moderation/agencies");
        moderation.RequireAuthorization(ModerationEndpointRouteBuilderExtensions.ModeratorPolicy);
        moderation.WithMetadata(MarketManagementEndpointMetadata.Instance);
        moderation.MapGet(string.Empty, ListPendingAsync).WithTags("Agency Moderation").WithSummary("List pending agency verifications").WithName("ListPendingAgencies");
        moderation.MapPost("/{agencyId}/verify", (string agencyId, IAuthenticatedActorAccessor actor, DecideAgencyVerificationUseCase useCase, HttpContext http, CancellationToken token) =>
            DecideAsync(agencyId, AgencyVerificationDecision.Verify, null, actor, useCase, http, token)).WithTags("Agency Moderation").WithSummary("Verify an agency").WithName("VerifyAgency");
        moderation.MapPost("/{agencyId}/reject", (string agencyId, RejectAgencyRequest? request, IAuthenticatedActorAccessor actor, DecideAgencyVerificationUseCase useCase, HttpContext http, CancellationToken token) =>
            DecideAsync(agencyId, AgencyVerificationDecision.Reject, request?.Note, actor, useCase, http, token)).WithTags("Agency Moderation").WithSummary("Reject an agency").WithName("RejectAgency");

        moderation.MapPost("/{agencyId}/packages", AssignPackageAsync).WithTags("Agency Moderation").WithSummary("Assign a package to an agency").WithName("AssignAgencyPackage");
        moderation.MapDelete("/{agencyId}/packages/{packageId}", RevokePackageAsync).WithTags("Agency Moderation").WithSummary("Revoke an agency package").WithName("RevokeAgencyPackage");
        moderation.MapGet("/{agencyId}/packages", ListPackagesAsync).WithTags("Agency Moderation").WithSummary("List agency packages").WithName("ListAgencyPackages");
        moderation.MapGet("/search", SearchForModerationAsync).WithTags("Agency Moderation").WithSummary("Find agencies by name or owner email").WithName("SearchAgenciesForModeration");
        moderation.MapGet("/{agencyId}", GetForModerationAsync).WithTags("Agency Moderation").WithSummary("Get an agency with its owner email and active package").WithName("GetAgencyForModeration");

        endpoints.MapGet("/api/market/quota", GetQuotaAsync).RequireMappedUserManagement().WithTags("Agencies").WithSummary("Get my listing quota").WithName("GetMyListingQuota");

        return endpoints;
    }

    internal static async Task<IResult> GetMineAsync(IAuthenticatedActorAccessor actor, GetMyAgencyUseCase useCase, AgencyReviewPolicy review, HttpContext http, CancellationToken token)
    {
        Result<Agency> result = await useCase.ExecuteAsync(actor.GetRequiredUserId(), token);
        http.Response.Headers.CacheControl = "no-store";
        return result.IsSuccess
            ? Results.Ok(ToOwnerResponse(result.Value) with { NewNamesWait = review.HoldsNewNames })
            : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    /// <summary>Closes the actor's agency. The expected version is passed as <c>?version=</c>.</summary>
    internal static async Task<IResult> CloseMineAsync(string? version, IAuthenticatedActorAccessor actor, CloseMyAgencyUseCase useCase, HttpContext http, CancellationToken token)
    {
        http.Response.Headers.CacheControl = "no-store";

        if (!long.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out long expectedVersion) || expectedVersion <= 0)
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);

        Result result = await useCase.ExecuteAsync(actor.GetRequiredUserId(), expectedVersion, token);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> SaveMineAsync(SaveAgencyRequest? request, IAuthenticatedActorAccessor actor, SaveMyAgencyUseCase useCase, HttpContext http, CancellationToken token)
    {
        if (request is null || request.Name is null || request.City is null)
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);

        Result<Agency> result = await useCase.ExecuteAsync(
            actor.GetRequiredUserId(),
            new SaveAgencyCommand(request.Name, request.Description, request.Governorate, request.City, request.Version),
            token);

        return result.IsSuccess ? Results.Ok(ToOwnerResponse(result.Value)) : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> RequestVerificationAsync(VerificationRequest? request, IAuthenticatedActorAccessor actor, RequestAgencyVerificationUseCase useCase, HttpContext http, CancellationToken token)
    {
        if (request is null || request.RegistrationNumber is null || request.Version is not > 0)
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);

        Result<Agency> result = await useCase.ExecuteAsync(actor.GetRequiredUserId(), request.RegistrationNumber, request.Version.Value, token);
        return result.IsSuccess ? Results.Ok(ToOwnerResponse(result.Value)) : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> RequestReviewAsync(IAuthenticatedActorAccessor actor, RequestAgencyReviewUseCase useCase, HttpContext http, CancellationToken token)
    {
        Result result = await useCase.ExecuteAsync(actor.GetRequiredUserId(), token);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> ListPublicAsync(string? governorate, string? q, string? page, ListPublicAgenciesUseCase useCase, HttpContext http, CancellationToken token)
    {
        int number = 1;
        if (!string.IsNullOrEmpty(page) && !int.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out number))
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);

        Result<AgencyDirectoryPage> result = await useCase.ExecuteAsync(governorate, q, number, token);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, http);

        http.Response.Headers.CacheControl = "public, max-age=0, must-revalidate";
        return Results.Ok(new AgencyDirectoryResponse(
            [.. result.Value.Items.Select(item => new AgencyInDirectoryResponse(
                item.Agency.Id,
                item.Agency.Name,
                item.Agency.Description,
                item.Agency.Governorate,
                item.Agency.City,
                item.Agency.IsVerified,
                item.PublishedListings,
                item.AverageRating,
                item.ReviewCount))],
            number,
            result.Value.HasMore));
    }

    internal static async Task<IResult> GetPublicAsync(string agencyId, GetPublicAgencyUseCase useCase, HttpContext http, CancellationToken token)
    {
        string? pageValue = http.Request.Query["page"];
        int page = 1;
        if (!Guid.TryParse(agencyId, out Guid parsed) ||
            (!string.IsNullOrEmpty(pageValue) && !int.TryParse(pageValue, NumberStyles.None, CultureInfo.InvariantCulture, out page)))
        {
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);
        }

        Result<PublicAgencyPage> result = await useCase.ExecuteAsync(parsed, page, token);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, http);

        Agency agency = result.Value.Agency;
        http.Response.Headers.CacheControl = "public, max-age=0, must-revalidate";

        return Results.Ok(new PublicAgencyResponse(
            new PublicAgencyProfileResponse(agency.Id, agency.Name, agency.Description, agency.Governorate, agency.City, agency.IsVerified, agency.VerifiedAt),
            [.. result.Value.Listings.Select(item => PublicMarketListingEndpointRouteBuilderExtensions.ToResponse(item, agency))],
            page,
            result.Value.HasMore));
    }

    internal static async Task<IResult> ListPendingAsync(IAgencyRepository agencies, FindAgencyNamesakesUseCase namesakes, HttpContext http, CancellationToken token)
    {
        IReadOnlyList<Agency> pending = await agencies.ListByStatusAsync(AgencyVerificationStatus.Pending, 100, token);
        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new PendingAgenciesResponse(
            [.. pending.Select(ToOwnerResponse)],
            ToResponse(await namesakes.ExecuteAsync(pending, token))));
    }

    internal static async Task<IResult> DecideAsync(string agencyId, AgencyVerificationDecision decision, string? note, IAuthenticatedActorAccessor actor, DecideAgencyVerificationUseCase useCase, HttpContext http, CancellationToken token)
    {
        if (!Guid.TryParse(agencyId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(AgencyErrors.InvalidRequest, http);

        Result<Agency> result = await useCase.ExecuteAsync(parsed, actor.GetRequiredUserId(), decision, note, token);
        return result.IsSuccess ? Results.Ok(ToOwnerResponse(result.Value)) : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> GetQuotaAsync(IAuthenticatedActorAccessor actor, GetListingQuotaUseCase useCase, IPublishingStopStore stops, HttpContext http, CancellationToken token)
    {
        ListingQuotaInfo info = await useCase.ExecuteAsync(actor.GetRequiredUserId(), token);
        PublishingStop? stop = await stops.FindAsync(actor.GetRequiredUserId(), token);
        http.Response.Headers.CacheControl = "no-store";

        return Results.Ok(new QuotaResponse(
            info.Quota,
            info.ActiveListings,
            info.Remaining,
            info.ActivePackage is { } package
                ? new PackageResponse(package.Id, package.ListingQuota, package.ExpiresAt, package.Note, package.CreatedAt)
                : null,
            stop is null ? null : new PublishingStopEndpoints.PublishingStopResponse(stop.StoppedAt, stop.Reason)));
    }

    internal static async Task<IResult> AssignPackageAsync(
        string agencyId, AssignPackageRequest? request, IAuthenticatedActorAccessor actor,
        AssignAgencyPackageUseCase useCase, HttpContext http, CancellationToken token)
    {
        if (!Guid.TryParse(agencyId, out Guid parsed) || request is null || request.ListingQuota is not > 0 || request.DurationDays is not > 0)
            return ErrorResultMapper.ToProblemResult(AgencyPackageErrors.InvalidRequest, http);

        Result<AgencyPackage> result = await useCase.ExecuteAsync(parsed, actor.GetRequiredUserId(), request.ListingQuota.Value, request.DurationDays.Value, request.Note, request.PackageId, token);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, http);

        AgencyPackage package = result.Value;
        return Results.Created(
            $"/api/moderation/agencies/{agencyId}/packages",
            new PackageResponse(package.Id, package.ListingQuota, package.ExpiresAt, package.Note, package.CreatedAt));
    }

    internal static async Task<IResult> RevokePackageAsync(
        string agencyId, string packageId, IAuthenticatedActorAccessor actor,
        RevokeAgencyPackageUseCase useCase, HttpContext http, CancellationToken token)
    {
        if (!Guid.TryParse(agencyId, out Guid parsedAgencyId) || !Guid.TryParse(packageId, out Guid parsedPackageId))
            return ErrorResultMapper.ToProblemResult(AgencyPackageErrors.InvalidRequest, http);

        Result result = await useCase.ExecuteAsync(parsedAgencyId, parsedPackageId, actor.GetRequiredUserId(), token);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> ListPackagesAsync(
        string agencyId,
        IAgencyPackageRepository packages, HttpContext http, CancellationToken token)
    {
        if (!Guid.TryParse(agencyId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(AgencyPackageErrors.InvalidRequest, http);

        IReadOnlyList<AgencyPackage> all = await packages.ListByAgencyAsync(parsed, token);
        http.Response.Headers.CacheControl = "no-store";

        return Results.Ok(new PackageListResponse([.. all.Select(p =>
            new PackageDetailResponse(p.Id, p.ListingQuota, p.ExpiresAt, p.Note, p.CreatedAt, p.IsRevoked, p.RevokedAt))]));
    }

    internal static async Task<IResult> SearchForModerationAsync(SearchAgenciesForModerationUseCase useCase, HttpContext http, CancellationToken token)
    {
        http.Response.Headers.CacheControl = "no-store";

        string? pageValue = http.Request.Query["page"];
        int page = 1;
        if (!string.IsNullOrEmpty(pageValue) && !int.TryParse(pageValue, NumberStyles.None, CultureInfo.InvariantCulture, out page))
            return ErrorResultMapper.ToProblemResult(AgencyModerationErrors.InvalidRequest, http);

        Result<AgencyForModerationPage> result = await useCase.ExecuteAsync(http.Request.Query["q"], page, token);
        return result.IsSuccess
            ? Results.Ok(new ModerationAgenciesResponse([.. result.Value.Items.Select(ToModerationResponse)], page, result.Value.HasMore))
            : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static async Task<IResult> GetForModerationAsync(string agencyId, GetAgencyForModerationUseCase useCase, FindAgencyNamesakesUseCase namesakes, HttpContext http, CancellationToken token)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!Guid.TryParse(agencyId, out Guid parsed))
            return ErrorResultMapper.ToProblemResult(AgencyModerationErrors.NotFound, http);

        Result<AgencyForModeration> result = await useCase.ExecuteAsync(parsed, token);
        return result.IsSuccess
            ? Results.Ok(ToModerationResponse(result.Value) with
            {
                Namesakes = ToResponse(await namesakes.ExecuteAsync([result.Value.Agency], token)).GetValueOrDefault(parsed, []),
            })
            : ErrorResultMapper.ToProblemResult(result.Error, http);
    }

    internal static Dictionary<Guid, IReadOnlyList<NamesakeResponse>> ToResponse(IReadOnlyDictionary<Guid, IReadOnlyList<NamedAgency>> namesakes) =>
        namesakes.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyList<NamesakeResponse>)[.. entry.Value.Select(agency =>
                new NamesakeResponse(agency.Id, agency.Name, agency.City, agency.Status.ToString(), agency.IsSuspended))]);

    private static ModerationAgencyResponse ToModerationResponse(AgencyForModeration item) =>
        new(
            item.Agency.Id,
            item.Agency.OwnerUserId,
            item.Agency.Name,
            item.Agency.Governorate,
            item.Agency.City,
            item.Agency.VerificationStatus.ToString(),
            item.Agency.RegistrationNumber,
            item.Agency.VerifiedAt,
            item.Agency.SuspensionReason,
            item.Agency.ReviewRequestedAt,
            item.OwnerEmail,
            item.ActivePackage is { } package
                ? new PackageResponse(package.Id, package.ListingQuota, package.ExpiresAt, package.Note, package.CreatedAt)
                : null);

    private static OwnerAgencyResponse ToOwnerResponse(Agency agency) =>
        new(
            agency.Id,
            agency.Version,
            agency.Name,
            agency.Description,
            agency.Governorate,
            agency.City,
            agency.VerificationStatus.ToString(),
            agency.RegistrationNumber,
            agency.VerificationNote,
            agency.VerifiedAt,
            agency.SuspensionReason,
            agency.ReviewRequestedAt);

    internal sealed record SaveAgencyRequest(string? Name, string? Description, string? Governorate, string? City, long? Version);

    internal sealed record VerificationRequest(string? RegistrationNumber, long? Version);

    internal sealed record RejectAgencyRequest(string? Note);

    /// <summary>The owner's and moderators' view; includes the registration number.</summary>
    internal sealed record OwnerAgencyResponse(
        Guid AgencyId,
        long Version,
        string Name,
        string? Description,
        string? Governorate,
        string City,
        string VerificationStatus,
        string? RegistrationNumber,
        string? VerificationNote,
        DateTimeOffset? VerifiedAt,
        string? SuspensionReason,
        DateTimeOffset? ReviewRequestedAt)
    {
        /// <summary>Whether a new name waits for moderators (ADR-0203); only when the owner loads the agency.</summary>
        public bool? NewNamesWait { get; init; }
    }

    internal sealed record PendingAgenciesResponse(
        IReadOnlyList<OwnerAgencyResponse> Items,
        IReadOnlyDictionary<Guid, IReadOnlyList<NamesakeResponse>> Namesakes);

    /// <summary>Another agency with the same name, for moderators (ADR-0197).</summary>
    internal sealed record NamesakeResponse(Guid AgencyId, string Name, string City, string VerificationStatus, bool Suspended);

    /// <summary>The moderators' view: the owner's email and the package that sets the listing quota.</summary>
    internal sealed record ModerationAgencyResponse(
        Guid AgencyId,
        Guid OwnerUserId,
        string Name,
        string? Governorate,
        string City,
        string VerificationStatus,
        string? RegistrationNumber,
        DateTimeOffset? VerifiedAt,
        string? SuspensionReason,
        DateTimeOffset? ReviewRequestedAt,
        string? OwnerEmail,
        PackageResponse? ActivePackage)
    {
        /// <summary>Other agencies with the same name; only for a single agency.</summary>
        public IReadOnlyList<NamesakeResponse>? Namesakes { get; init; }
    }

    internal sealed record ModerationAgenciesResponse(IReadOnlyList<ModerationAgencyResponse> Items, int Page, bool HasMore);

    /// <summary>The public profile; never includes the owner or the registration number.</summary>
    internal sealed record PublicAgencyProfileResponse(
        Guid AgencyId,
        string Name,
        string? Description,
        string? Governorate,
        string City,
        bool Verified,
        DateTimeOffset? VerifiedAt);

    /// <summary>An agency in the directory; like its profile, without the owner and the registration number.</summary>
    internal sealed record AgencyInDirectoryResponse(
        Guid AgencyId,
        string Name,
        string? Description,
        string? Governorate,
        string City,
        bool Verified,
        int PublishedListings,
        double? AverageRating,
        int ReviewCount);

    internal sealed record AgencyDirectoryResponse(IReadOnlyList<AgencyInDirectoryResponse> Items, int Page, bool HasMore);

    internal sealed record PublicAgencyResponse(
        PublicAgencyProfileResponse Agency,
        IReadOnlyList<PublicMarketListingEndpointRouteBuilderExtensions.PublicMarketListingResponse> Items,
        int Page,
        bool HasMore);

    internal sealed record AssignPackageRequest(int? ListingQuota, int? DurationDays, string? Note, Guid? PackageId = null);

    internal sealed record PackageResponse(Guid PackageId, int ListingQuota, DateTimeOffset ExpiresAt, string? Note, DateTimeOffset CreatedAt);

    internal sealed record PackageDetailResponse(
        Guid PackageId, int ListingQuota, DateTimeOffset ExpiresAt, string? Note,
        DateTimeOffset CreatedAt, bool IsRevoked, DateTimeOffset? RevokedAt);

    internal sealed record PackageListResponse(IReadOnlyList<PackageDetailResponse> Items);

    internal sealed record QuotaResponse(int Quota, int ActiveListings, int Remaining, PackageResponse? ActivePackage, PublishingStopEndpoints.PublishingStopResponse? PublishingStop);
}
