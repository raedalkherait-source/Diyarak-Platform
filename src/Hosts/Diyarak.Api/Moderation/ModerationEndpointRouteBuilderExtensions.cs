using System.Globalization;
using Diyarak.Api.Market;
using Diyarak.Api.RateLimiting;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Listing;
using Microsoft.AspNetCore.OutputCaching;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Moderation;

internal static class ModerationEndpointRouteBuilderExtensions
{
    internal const string ModeratorPolicy = "moderator";

    internal static IServiceCollection AddModeration(this IServiceCollection services, IConfiguration configuration)
    {
        ModeratorOptions moderators = ModeratorOptions.Load(configuration);
        services.AddSingleton(moderators);
        services.AddSingleton<IConfiguredModerators>(moderators);
        services.AddScoped<ModeratorRoleResolver>();
        services.AddScoped<IAuthorizationHandler, ModeratorAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, AdministratorAuthorizationHandler>();

        ReviewBeforePublicationMode review = ReviewBeforePublicationSetting.Load(configuration);
        services.AddScoped(provider => new ReviewBeforePublicationPolicy(review, provider.GetRequiredService<IPublicationHistory>(), provider.GetRequiredService<IPublishingStopStore>(), provider.GetRequiredService<IPhotoCopyStore>()));
        services.AddScoped(provider => new ListingChangeRecorder(review, provider.GetRequiredService<IListingChangeStore>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<IPhotoCopyStore>()));
        services.AddSingleton(new Diyarak.Market.Application.OffPlanProjects.ProjectReviewPolicy(review));
        services.AddSingleton(new Diyarak.Market.Application.Contractors.ContractorReviewPolicy(review));
        services.AddSingleton(new Diyarak.Market.Application.Agencies.AgencyReviewPolicy(review));
        services.AddAuthorizationBuilder()
            .AddPolicy(
                ModeratorPolicy,
                policy => policy.RequireAuthenticatedUser().AddRequirements(new ModeratorRequirement()))
            .AddPolicy(
                ModeratorManagementEndpoints.AdministratorPolicy,
                policy => policy.RequireAuthenticatedUser().AddRequirements(new AdministratorRequirement()));

        services.AddScoped<ReportListingUseCase>();
        services.AddScoped<ListModerationQueueUseCase>();
        services.AddScoped<ListSuspendedListingsUseCase>();
        services.AddScoped<GetListingForModerationUseCase>();
        services.AddScoped<ListChangedListingsUseCase>();
        services.AddScoped<AcceptListingChangesUseCase>();
        services.AddScoped<ListUnusualPricesUseCase>();
        services.AddScoped<AcceptUnusualPriceUseCase>();
        services.AddScoped<ModerateListingUseCase>();
        services.AddScoped<RequestListingReviewUseCase>();
        return services;
    }

    /// <summary>Anonymous reporting of a public listing, a review or a project; mapped regardless of authentication.</summary>
    internal static IEndpointRouteBuilder MapPublicReportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapPost("/api/market/public/listings/{listingId}/reports", ReportAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ReportPolicy)
            .WithTags("Moderation").WithSummary("Report a listing").WithName("ReportListing");

        // Shares the per-client report limit with listings.
        endpoints
            .MapPost("/api/market/public/reviews/{reviewId}/reports", ReportReviewAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.ReportPolicy)
            .WithTags("Moderation").WithSummary("Report a review").WithName("ReportReview");

        endpoints.MapProjectReportEndpoint();
        endpoints.MapContractorReportEndpoint();
        endpoints.MapAgencyReportEndpoint();
        endpoints.MapSupportMessageEndpoint();

        return endpoints;
    }

    internal static IEndpointRouteBuilder MapModerationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapDecisionNewsEndpoint();

        RouteGroupBuilder group = endpoints.MapGroup("/api/moderation");
        group.RequireAuthorization(ModeratorPolicy);
        group.WithMetadata(MarketManagementEndpointMetadata.Instance);

        group.MapGet("/access", Access).WithTags("Moderation").WithSummary("Check that the signed-in user is a moderator, and whether an administrator").WithName("CheckModeratorAccess");
        group.MapGet("/waiting", WaitingAsync).WithTags("Moderation").WithSummary("Count what waits for a moderator").WithName("CountWaitingWork");
        group.MapGet("/system", SystemAsync).WithTags("Moderation").WithSummary("Show the state of backups, disk space and photo files").WithName("GetSystemStatus");
        group.MapGet("/queue", QueueAsync).WithTags("Moderation").WithSummary("List moderation queue").WithName("ListModerationQueue");
        group.MapGet("/suspended", SuspendedAsync).WithTags("Moderation").WithSummary("List suspended listings").WithName("ListSuspendedListings");
        group.MapGet("/pending", PendingAsync).WithTags("Moderation").WithSummary("List listings waiting for review before publication, longest waiting first").WithName("ListListingsPendingReview");
        group.MapGet("/changed", ChangedAsync).WithTags("Moderation").WithSummary("List published listings that changed after publication, longest waiting first").WithName("ListChangedListings");
        group.MapGet("/unusual-prices", UnusualPricesAsync).WithTags("Moderation").WithSummary("List published listings whose price is far from comparable ones, latest first").WithName("ListUnusualPrices");
        group.MapPost("/unusual-prices/{listingId}/accept", AcceptPriceAsync).WithTags("Moderation").WithSummary("Leave an unusual price, so that it is not listed again until it changes").WithName("AcceptUnusualPrice");
        group.MapPost("/listings/{listingId}/accept-changes", AcceptChangesAsync).WithTags("Moderation").WithSummary("Leave a listing as its owner changed it").WithName("AcceptListingChanges");
        group.MapGet("/listings/{listingId}", GetAsync).WithTags("Moderation").WithSummary("Get listing for moderation").WithName("GetListingForModeration");
        group.MapGet("/listings/{listingId}/photos/{photoId}/content", GetPhotoContentAsync).RequireRateLimiting(ClientRateLimitingServiceCollectionExtensions.PhotoPolicy).WithTags("Moderation").WithSummary("Get photo content of a listing in any status").WithName("GetPhotoContentForModeration");
        group.MapPost("/listings/{listingId}/suspend", (string listingId, SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.Suspend, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Suspend a listing").WithName("SuspendListing");
        group.MapPost("/listings/{listingId}/reinstate", (string listingId, ReinstateRequest? request, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.Reinstate, null, actor, useCase, http, token, request?.ReturnFeaturedTime)).WithTags("Moderation").WithSummary("Reinstate a listing").WithName("ReinstateListing");
        group.MapPost("/listings/{listingId}/keep-suspended", (string listingId, SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.KeepSuspended, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Keep a suspended listing hidden with a new note").WithName("KeepListingSuspended");
        group.MapPost("/listings/{listingId}/approve", (string listingId, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.Approve, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Publish a listing waiting for review").WithName("ApproveListing");
        group.MapPost("/listings/{listingId}/reject", (string listingId, SuspendRequest? request, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.Reject, request?.Note, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Return a listing waiting for review to its publisher with a note").WithName("RejectListing");
        group.MapPost("/listings/{listingId}/dismiss-reports", (string listingId, IAuthenticatedActorAccessor actor, ModerateListingUseCase useCase, HttpContext http, CancellationToken token) =>
            ModerateAsync(listingId, ModerationAction.DismissReports, null, actor, useCase, http, token)).WithTags("Moderation").WithSummary("Dismiss reports on a listing").WithName("DismissListingReports");
        group.MapGet("/reviews", ReviewsAsync).WithTags("Moderation").WithSummary("List all reviews, newest first").WithName("ListReviewsForModeration");
        group.MapPost("/reviews/{reviewId}/remove", RemoveReviewAsync).WithTags("Moderation").WithSummary("Remove an abusive review").WithName("RemoveReview");
        group.MapPost("/reviews/{reviewId}/remove-reply", RemoveReviewReplyAsync).WithTags("Moderation").WithSummary("Remove an abusive answer to a review, and keep the review").WithName("RemoveReviewReply");
        group.MapGet("/reviews/reported", ReportedReviewsAsync).WithTags("Moderation").WithSummary("List reported reviews, longest waiting first").WithName("ListReportedReviews");
        group.MapPost("/reviews/{reviewId}/dismiss-reports", DismissReviewReportsAsync).WithTags("Moderation").WithSummary("Keep a reported review and dismiss its reports").WithName("DismissReviewReports");
        group.MapGet("/log", LogAsync).WithTags("Moderation").WithSummary("List moderator decisions, newest first").WithName("ListModerationLog");

        group.MapProjectModerationEndpoints();
        group.MapContractorModerationEndpoints();
        group.MapProfileChangeEndpoints();
        group.MapAgencyReportEndpoints();
        group.MapPublishingStopEndpoints();
        group.MapSupportMessageEndpoints();
        endpoints.MapModeratorManagementEndpoints();
        endpoints.MapAccountTransferEndpoints();
        return endpoints;
    }

    internal static async Task<IResult> ReportAsync(
        string listingId,
        ReportRequest? request,
        ReportListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            request is null ||
            !Enum.TryParse(request.Reason, ignoreCase: false, out ListingReportReason reason) ||
            !Enum.IsDefined(reason))
        {
            return ErrorResultMapper.ToProblemResult(ModerationErrors.InvalidRequest, httpContext);
        }

        Result<Guid> result = await useCase.ExecuteAsync(parsedListingId, reason, request.Comment, cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new ReportResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == ModerationErrors.TooManyReports ? StatusCodes.Status429TooManyRequests : null);
    }

    internal static async Task<IResult> ReportReviewAsync(
        string reviewId,
        ReportRequest? request,
        ReportReviewUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(reviewId, out Guid parsedReviewId) ||
            request is null ||
            !Enum.TryParse(request.Reason, ignoreCase: false, out ReviewReportReason reason) ||
            !Enum.IsDefined(reason))
        {
            return ErrorResultMapper.ToProblemResult(ReviewReportErrors.InvalidRequest, httpContext);
        }

        Result<Guid> result = await useCase.ExecuteAsync(parsedReviewId, reason, request.Comment, cancellationToken);

        return result.IsSuccess
            ? Results.Accepted(value: new ReportResponse(result.Value))
            : ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == ReviewReportErrors.TooManyReports ? StatusCodes.Status429TooManyRequests : null);
    }

    internal static async Task<IResult> ReportedReviewsAsync(
        ListReportedReviewsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        string? pageValue = httpContext.Request.Query["page"];
        int page = 1;
        if (!string.IsNullOrEmpty(pageValue) && !int.TryParse(pageValue, NumberStyles.None, CultureInfo.InvariantCulture, out page))
            return ErrorResultMapper.ToProblemResult(ReviewModerationErrors.InvalidRequest, httpContext);

        Result<ReportedReviewPage> result = await useCase.ExecuteAsync(page, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new ReportedReviewsResponse(
            [.. result.Value.Items.Select(item => new ReportedReviewResponse(
                item.Review.Review.Id,
                item.Review.Review.SubjectType,
                item.Review.Review.SubjectId,
                item.Review.SubjectName,
                item.Review.Review.Rating,
                item.Review.Review.Comment,
                item.Review.Review.CreatedAt,
                item.Review.Review.Reply?.Text,
                item.Review.Review.AuthorUserId,
                item.Review.AuthorIsStopped,
                item.ReportCount,
                [.. item.LatestReports.Select(report => new ModerationReportResponse(report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))]))],
            page,
            result.Value.HasMore));
    }

    internal static async Task<IResult> DismissReviewReportsAsync(
        string reviewId,
        IAuthenticatedActorAccessor actor,
        DismissReviewReportsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(reviewId, out Guid parsedReviewId))
            return ErrorResultMapper.ToProblemResult(ReviewErrors.NotFound, httpContext);

        Result result = await useCase.ExecuteAsync(parsedReviewId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> QueueAsync(ListModerationQueueUseCase useCase, CancellationToken cancellationToken)
    {
        IReadOnlyList<ModerationQueueItem> items = await useCase.ExecuteAsync(cancellationToken);
        return Results.Ok(new ModerationQueueResponse([.. items.Select(ToItemResponse)]));
    }

    /// <summary>
    /// Tells moderators whether they are also administrators; the group's policy answers 403 to
    /// everyone else. The portal asks it to link moderators to the review panel (ADR-0105) and
    /// administrators to moderator management (ADR-0107), without loading any queue.
    /// </summary>
    internal static IResult Access(HttpContext httpContext)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        bool administrator = httpContext.Features.Get<ModeratorRoleFeature>()?.IsAdministrator ?? false;
        return Results.Ok(new ModeratorAccessResponse(administrator));
    }

    /// <summary>As many as the daily email to moderators says (ADR-0207, ADR-0279).</summary>
    internal static async Task<IResult> WaitingAsync(IWaitingWorkQuery work, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new WaitingWorkResponse(await work.CountAsync(cancellationToken)));
    }

    /// <summary>Problems on the server that nobody would notice otherwise (ADR-0119).</summary>
    internal static async Task<IResult> SystemAsync(GetSystemStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        SystemStatus status = await useCase.ExecuteAsync(cancellationToken);
        return Results.Ok(new SystemStatusResponse(
            [.. status.Problems.Select(problem => problem.ToString())],
            status.DatabaseBackupAt,
            status.PhotoBackupAt,
            status.Space?.FreeBytes,
            status.Space?.TotalBytes,
            status.StuckPhotoFiles,
            status.SignInCodes.FailedEmails,
            status.SignInCodes.UnusedEmails,
            status.SignInCodes.UnusedNewAddressCodes,
            status.OutsideCopyAt,
            status.Mail?.Sent ?? 0,
            status.Mail?.DailyLimit ?? 0,
            status.Mail?.SentLastHour ?? 0,
            status.Mail?.HourlyLimit ?? 0,
            status.UnusedNewAddressCodesLastHour,
            status.UpdatedAt,
            status.MonitoredAt,
            status.FailingWork ?? [],
            status.BackupTestedAt));
    }

    internal static async Task<IResult> LogAsync(
        ListModerationLogUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        string? pageValue = httpContext.Request.Query["page"];
        int page = 1;
        if (!string.IsNullOrEmpty(pageValue) && !int.TryParse(pageValue, NumberStyles.None, CultureInfo.InvariantCulture, out page))
            return ErrorResultMapper.ToProblemResult(ModerationLogErrors.InvalidRequest, httpContext);

        Result<ModerationLogPage> result = await useCase.ExecuteAsync(page, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new ModerationLogResponse(
            [.. result.Value.Items.Select(ToLogItemResponse)],
            page,
            result.Value.HasMore));
    }

    internal static async Task<IResult> ReviewsAsync(
        ListReviewsForModerationUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        string? pageValue = httpContext.Request.Query["page"];
        int page = 1;
        if (!string.IsNullOrEmpty(pageValue) && !int.TryParse(pageValue, NumberStyles.None, CultureInfo.InvariantCulture, out page))
            return ErrorResultMapper.ToProblemResult(ReviewModerationErrors.InvalidRequest, httpContext);

        Result<ReviewModerationPage> result = await useCase.ExecuteAsync(page, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new ModerationReviewsResponse(
            [.. result.Value.Items.Select(ModerationReviewResponse.From)],
            page,
            result.Value.HasMore));
    }

    internal static async Task<IResult> RemoveReviewAsync(
        string reviewId,
        RemoveReviewRequest? request,
        IAuthenticatedActorAccessor actor,
        RemoveReviewUseCase useCase,
        IOutputCacheStore cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(reviewId, out Guid parsedReviewId))
            return ErrorResultMapper.ToProblemResult(ReviewErrors.NotFound, httpContext);

        Result result = await useCase.ExecuteAsync(parsedReviewId, actor.GetRequiredUserId(), request?.Note, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        // The review disappears from public pages and ratings at once.
        await cache.EvictByTagAsync(MarketReviewEndpointRouteBuilderExtensions.CacheTag, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> RemoveReviewReplyAsync(
        string reviewId,
        RemoveReviewRequest? request,
        IAuthenticatedActorAccessor actor,
        RemoveReviewReplyUseCase useCase,
        IOutputCacheStore cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        if (!Guid.TryParse(reviewId, out Guid parsedReviewId))
            return ErrorResultMapper.ToProblemResult(ReviewErrors.NotFound, httpContext);

        Result result = await useCase.ExecuteAsync(parsedReviewId, actor.GetRequiredUserId(), request?.Note, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        await cache.EvictByTagAsync(MarketReviewEndpointRouteBuilderExtensions.CacheTag, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> SuspendedAsync(ListSuspendedListingsUseCase useCase, CancellationToken cancellationToken)
    {
        IReadOnlyList<MarketListing> listings = await useCase.ExecuteAsync(cancellationToken);
        return Results.Ok(new ModerationListingCollectionResponse([.. listings.Select(ToListingResponse)]));
    }

    internal static async Task<IResult> PendingAsync(ListPendingReviewListingsUseCase useCase, IPhotoCopyStore copies, CancellationToken cancellationToken)
    {
        IReadOnlyList<MarketListing> listings = await useCase.ExecuteAsync(cancellationToken);
        IReadOnlyList<StoppedPhotoUse> stopped = await copies.ListStoppedAsync([.. listings.Select(listing => listing.Id)], cancellationToken);
        IReadOnlyList<OwnPhotoCopy> own = await copies.ListOwnAsync([.. listings.Select(listing => listing.Id)], onlyTakenDown: true, cancellationToken);
        return Results.Ok(new PendingListingCollectionResponse(
            [.. listings.Select(ToListingResponse)],
            [.. stopped.Select(use => use.ListingId).Distinct()],
            [.. own.Select(copy => copy.ListingId).Distinct()]));
    }

    internal static async Task<IResult> ChangedAsync(ListChangedListingsUseCase useCase, IPhotoCopyStore copies, CancellationToken cancellationToken)
    {
        IReadOnlyList<ChangedListing> listings = await useCase.ExecuteAsync(cancellationToken);
        Guid[] ids = [.. listings.Select(item => item.Listing.Id)];
        IReadOnlyList<StoppedPhotoUse> stopped = await copies.ListStoppedAsync(ids, cancellationToken);
        IReadOnlyList<OwnPhotoCopy> own = await copies.ListOwnAsync(ids, onlyTakenDown: true, cancellationToken);
        return Results.Ok(new ChangedListingCollectionResponse(
            [.. listings.Select(item => new ChangedListingResponse(ToListingResponse(item.Listing), ToChangesResponse(item.Changes)))],
            [.. stopped.Select(use => use.ListingId).Distinct()],
            [.. own.Select(copy => copy.ListingId).Distinct()]));
    }

    internal static async Task<IResult> UnusualPricesAsync(ListUnusualPricesUseCase useCase, CancellationToken cancellationToken)
    {
        IReadOnlyList<UnusualPrice> prices = await useCase.ExecuteAsync(cancellationToken);
        return Results.Ok(new UnusualPriceCollectionResponse(
        [
            .. prices.Select(item => new UnusualPriceResponse(
                item.ListingId,
                item.Headline,
                item.TransactionIntent.ToString(),
                new MarketListingEndpointRouteBuilderExtensions.MarketListingPriceResponse(
                    false, item.Price.Amount?.Amount, item.Price.Amount?.Currency.Code, item.Price.RentPeriod?.ToString(), item.Price.IsNegotiable),
                item.Since,
                item.PricePerSquareMeter,
                item.MedianPricePerSquareMeter,
                item.ComparedListings,
                item.Governorate.ToString(),
                item.District)),
        ]));
    }

    internal static async Task<IResult> AcceptPriceAsync(
        string listingId,
        AcceptPriceRequest? request,
        IAuthenticatedActorAccessor actor,
        AcceptUnusualPriceUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            !Enum.TryParse(request?.TransactionIntent, out TransactionIntent intent) ||
            !Currency.TryCreate(request?.Currency, out Currency? currency) ||
            request?.PricePerSquareMeter is not { } price)
        {
            return ErrorResultMapper.ToProblemResult(ModerationErrors.InvalidRequest, httpContext);
        }

        Result result = await useCase.ExecuteAsync(parsedListingId, actor.GetRequiredUserId(), new AcceptedPrice(intent, currency, price), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> AcceptChangesAsync(
        string listingId,
        AcceptChangesRequest? request,
        IAuthenticatedActorAccessor actor,
        AcceptListingChangesUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) || request?.LastAt is not { } lastAt)
            return ErrorResultMapper.ToProblemResult(ModerationErrors.InvalidRequest, httpContext);

        // The database takes times in UTC only.
        Result result = await useCase.ExecuteAsync(parsedListingId, actor.GetRequiredUserId(), lastAt.ToUniversalTime(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> GetAsync(
        string listingId,
        GetListingForModerationUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId))
            return ErrorResultMapper.ToProblemResult(ModerationErrors.ListingNotFound, httpContext);

        Result<ModerationListingDetail> result = await useCase.ExecuteAsync(parsedListingId, cancellationToken);
        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        ModerationListingDetail detail = result.Value;
        return Results.Ok(new ModerationListingDetailResponse(
            ToListingResponse(detail.Listing),
            [.. detail.OpenReports.Select(report => new ModerationReportResponse(report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))],
            detail.Property is { } property ? MarketPropertyEndpointRouteBuilderExtensions.ToResponse(property) : null,
            [.. detail.Photos.Select(photo => new ModerationPhotoResponse(
                photo.Id,
                photo.Position,
                $"/api/moderation/listings/{detail.Listing.Id}/photos/{photo.Id}/content"))],
            [.. detail.History.Select(ToLogItemResponse)],
            detail.Changes is { } changes ? ToChangesResponse(changes) : null,
            detail.Listing.Description?.Value,
            (int)detail.FeaturedTimePassed.TotalHours,
            detail.PublisherUsesStoppedNumber,
            [.. detail.Copies.Select(copy => new PhotoCopyResponse(
                copy.ListingId, copy.Headline, copy.Status.ToString(), copy.PublisherUserId, copy.PublisherStopped, copy.Photos))],
            [.. detail.StoppedPhotos.Select(use => new StoppedPhotoResponse(use.StoppedUserId, use.StoppedEmail))],
            [.. detail.OwnCopies.Select(copy => new OwnPhotoCopyResponse(copy.OtherId, copy.Headline, copy.Status.ToString(), copy.TakenDown, copy.Photos))]));
    }

    /// <summary>A photo of a listing in any status, for a moderator reviewing it (ADR-0091).</summary>
    internal static async Task<IResult> GetPhotoContentAsync(
        string listingId,
        string photoId,
        GetListingPhotoContentUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) || !Guid.TryParse(photoId, out Guid parsedPhotoId))
            return ErrorResultMapper.ToProblemResult(ListingPhotoErrors.InvalidIdentifier, httpContext);

        Result<ListingPhotoContent> result = await useCase.ExecuteForModeratorAsync(parsedListingId, parsedPhotoId, cancellationToken);
        return result.IsSuccess
            ? Results.Stream(result.Value.Content, result.Value.Photo.Format.ToContentType())
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static ModerationLogItemResponse ToLogItemResponse(ModerationLogItem item) =>
        new(
            item.Entry.Id,
            item.Entry.OccurredAt,
            item.ModeratorEmail,
            item.Entry.Action,
            item.Entry.SubjectType,
            item.Entry.SubjectId,
            item.Entry.Note,
            item.Entry.Details,
            item.SubjectEmail);

    internal static async Task<IResult> ModerateAsync(
        string listingId,
        ModerationAction action,
        string? note,
        IAuthenticatedActorAccessor actorAccessor,
        ModerateListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken,
        bool? returnFeaturedTime = null)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) || actorAccessor.UserId is not { } moderator)
            return ErrorResultMapper.ToProblemResult(ModerationErrors.InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(parsedListingId, moderator, action, note, returnFeaturedTime, cancellationToken: cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static ListingChangesResponse ToChangesResponse(ListingChanges changes) =>
        new(
            [.. Enum.GetValues<ListingChange>().Where(what => what != ListingChange.None && changes.What.HasFlag(what)).Select(what => what.ToString())],
            changes.PreviousHeadline,
            changes.FirstAt,
            changes.LastAt);

    private static ModerationItemResponse ToItemResponse(ModerationQueueItem item) =>
        new(
            ToListingResponse(item.Listing),
            [.. item.OpenReports.Select(report => new ModerationReportResponse(report.Id, report.Reason.ToString(), report.Comment, report.CreatedAt))]);

    private static ModerationListingResponse ToListingResponse(MarketListing listing) =>
        new(
            listing.Id,
            listing.Status.ToString(),
            listing.PublisherUserId,
            listing.Headline?.Value,
            listing.Context?.TransactionIntent.ToString(),
            listing.Price is { } price ? new MarketListingEndpointRouteBuilderExtensions.MarketListingPriceResponse(price.IsOnRequest, price.Amount?.Amount, price.Amount?.Currency.Code, price.RentPeriod?.ToString(), price.IsNegotiable) : null,
            listing.ModerationNote,
            listing.ClosureReason?.ToString(),
            listing.ReviewRequestedAt);

    internal sealed record SystemStatusResponse(
        IReadOnlyList<string> Problems,
        DateTimeOffset? DatabaseBackupAt,
        DateTimeOffset? PhotoBackupAt,
        long? FreeBytes,
        long? TotalBytes,
        int StuckPhotoFiles,
        int FailedCodeEmails,
        int UnusedCodeEmails,
        int UnusedNewAddressCodes,
        DateTimeOffset? OutsideCopyAt,
        int SentEmails,
        int DailyEmailLimit,
        int SentEmailsLastHour,
        int HourlyEmailLimit,
        int UnusedNewAddressCodesLastHour,
        DateTimeOffset? UpdatedAt,
        DateTimeOffset? MonitoredAt,
        IReadOnlyList<FailingWork> FailingWork,
        DateTimeOffset? BackupTestedAt);

    internal sealed record ReportRequest(string? Reason, string? Comment);

    internal sealed record ReportResponse(Guid ReportId);

    internal sealed record SuspendRequest(string? Note);

    /// <summary>Whether paid featured time that passed during the suspension is given back (ADR-0274).</summary>
    internal sealed record ReinstateRequest(bool? ReturnFeaturedTime);

    /// <summary>The price as it was shown.</summary>
    internal sealed record AcceptPriceRequest(string? TransactionIntent, string? Currency, decimal? PricePerSquareMeter);

    internal sealed record AcceptChangesRequest(DateTimeOffset? LastAt);

    internal sealed record ListingChangesResponse(IReadOnlyList<string> What, string? PreviousHeadline, DateTimeOffset FirstAt, DateTimeOffset LastAt);

    internal sealed record ChangedListingResponse(ModerationListingResponse Listing, ListingChangesResponse Changes);

    internal sealed record ChangedListingCollectionResponse(IReadOnlyList<ChangedListingResponse> Items, IReadOnlyList<Guid> WithStoppedPhotos, IReadOnlyList<Guid> WithPhotosTakenDown);

    internal sealed record ModerationReportResponse(Guid ReportId, string Reason, string? Comment, DateTimeOffset CreatedAt);

    /// <summary>The queue item's fields, plus what a moderator needs to review the listing (ADR-0091).</summary>
    internal sealed record ModerationListingDetailResponse(
        ModerationListingResponse Listing,
        IReadOnlyList<ModerationReportResponse> OpenReports,
        MarketPropertyEndpointRouteBuilderExtensions.MarketPropertyResponse? Property,
        IReadOnlyList<ModerationPhotoResponse> Photos,
        IReadOnlyList<ModerationLogItemResponse> History,
        ListingChangesResponse? Changes,
        string? Description,
        int FeaturedHoursPassed,
        bool PublisherUsesStoppedNumber,
        IReadOnlyList<PhotoCopyResponse> PhotoCopies,
        IReadOnlyList<StoppedPhotoResponse> StoppedPhotos,
        IReadOnlyList<OwnPhotoCopyResponse> OwnCopies);

    /// <summary>Another listing of the same publisher with the same photos (ADR-0319).</summary>
    internal sealed record OwnPhotoCopyResponse(Guid ListingId, string? Headline, string Status, bool TakenDown, int Photos);

    /// <summary>A listing of another account with the same photos (ADR-0313).</summary>
    internal sealed record PhotoCopyResponse(Guid ListingId, string? Headline, string Status, Guid PublisherUserId, bool PublisherStopped, int Photos);

    internal sealed record StoppedPhotoResponse(Guid UserId, string? Email);

    internal sealed record ModerationPhotoResponse(Guid PhotoId, int Position, string Url);

    internal sealed record UnusualPriceCollectionResponse(IReadOnlyList<UnusualPriceResponse> Items);

    internal sealed record UnusualPriceResponse(
        Guid ListingId,
        string? Headline,
        string TransactionIntent,
        MarketListingEndpointRouteBuilderExtensions.MarketListingPriceResponse Price,
        DateTimeOffset Since,
        decimal PricePerSquareMeter,
        decimal MedianPricePerSquareMeter,
        int ComparedListings,
        string Governorate,
        string? District);

    internal sealed record ModerationListingResponse(
        Guid ListingId,
        string Status,
        Guid PublisherUserId,
        string? Headline,
        string? TransactionIntent,
        MarketListingEndpointRouteBuilderExtensions.MarketListingPriceResponse? Price,
        string? ModerationNote,
        string? ClosureReason,
        DateTimeOffset? ReviewRequestedAt);

    internal sealed record ModerationItemResponse(ModerationListingResponse Listing, IReadOnlyList<ModerationReportResponse> OpenReports);

    internal sealed record ModerationQueueResponse(IReadOnlyList<ModerationItemResponse> Items);

    /// <summary>With the listings that have photos of a stopped account (ADR-0313).</summary>
    internal sealed record PendingListingCollectionResponse(IReadOnlyList<ModerationListingResponse> Items, IReadOnlyList<Guid> WithStoppedPhotos, IReadOnlyList<Guid> WithPhotosTakenDown);

    internal sealed record ModerationListingCollectionResponse(IReadOnlyList<ModerationListingResponse> Items);

    internal sealed record ModeratorAccessResponse(bool Administrator);

    internal sealed record WaitingWorkResponse(int Count);

    internal sealed record ModerationLogItemResponse(
        Guid Id,
        DateTimeOffset OccurredAt,
        string? ModeratorEmail,
        ModerationLogAction Action,
        ModerationLogSubject SubjectType,
        Guid SubjectId,
        string? Note,
        string? Details,
        string? SubjectEmail);

    internal sealed record RemoveReviewRequest(string? Note);

    internal sealed record ModerationReviewResponse(
        Guid ReviewId,
        ReviewSubjectType SubjectType,
        Guid SubjectId,
        string? SubjectName,
        int Rating,
        string? Comment,
        DateTimeOffset CreatedAt,
        string? Reply,
        Guid AuthorUserId,
        bool AuthorIsStopped)
    {
        internal static ModerationReviewResponse From(ReviewForModeration item) => new(
            item.Review.Id,
            item.Review.SubjectType,
            item.Review.SubjectId,
            item.SubjectName,
            item.Review.Rating,
            item.Review.Comment,
            item.Review.CreatedAt,
            item.Review.Reply?.Text,
            item.Review.AuthorUserId,
            item.AuthorIsStopped);
    }

    internal sealed record ModerationReviewsResponse(IReadOnlyList<ModerationReviewResponse> Items, int Page, bool HasMore);

    internal sealed record ReportedReviewResponse(
        Guid ReviewId,
        ReviewSubjectType SubjectType,
        Guid SubjectId,
        string? SubjectName,
        int Rating,
        string? Comment,
        DateTimeOffset CreatedAt,
        string? Reply,
        Guid AuthorUserId,
        bool AuthorIsStopped,
        int ReportCount,
        IReadOnlyList<ModerationReportResponse> Reports);

    internal sealed record ReportedReviewsResponse(IReadOnlyList<ReportedReviewResponse> Items, int Page, bool HasMore);

    internal sealed record ModerationLogResponse(IReadOnlyList<ModerationLogItemResponse> Items, int Page, bool HasMore);
}
