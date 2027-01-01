using System.Text.Json;
using System.Text.Json.Serialization;
using Diyarak.Api.ListingExpiry;
using Diyarak.Api.Moderation;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Market;

public static class MarketListingEndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapMarketListingEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints
            .MapPost(
                "/api/market/listings",
                CreateListingAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Create a draft listing").WithName("CreateListing");

        endpoints
            .MapGet(
                "/api/market/listings",
                ListOwnedListingsAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("List owned listings").WithName("ListOwnedListings");

        endpoints
            .MapGet(
                "/api/market/listings/{listingId}",
                GetListingAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Get an owned listing").WithName("GetOwnedListing");

        endpoints
            .MapGet(
                "/api/market/listings/review-before-publication",
                GetReviewBeforePublicationAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Check whether publishing a draft sends it to the moderators first").WithName("GetReviewBeforePublication");

        endpoints
            .MapMethods(
                "/api/market/listings/{listingId}",
                new[] { HttpMethods.Patch },
                UpdateListingAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Update a draft listing").WithName("UpdateListing");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/publish",
                PublishListingAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Publish a listing").WithName("PublishListing");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/pause",
                (string listingId, IAuthenticatedActorAccessor actorAccessor, ChangeListingStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
                    ChangeStatusAsync(listingId, ListingStatusChange.Pause, null, actorAccessor, useCase, httpContext, cancellationToken))
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Pause a published listing").WithName("PauseListing");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/resume",
                (string listingId, IAuthenticatedActorAccessor actorAccessor, ChangeListingStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
                    ChangeStatusAsync(listingId, ListingStatusChange.Resume, null, actorAccessor, useCase, httpContext, cancellationToken))
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Resume a paused listing").WithName("ResumeListing");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/close",
                (string listingId, CloseMarketListingRequest? request, IAuthenticatedActorAccessor actorAccessor, ChangeListingStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
                    Enum.TryParse(request?.Reason, ignoreCase: false, out ListingClosureReason reason) && Enum.IsDefined(reason)
                        ? ChangeStatusAsync(listingId, ListingStatusChange.Close, reason, actorAccessor, useCase, httpContext, cancellationToken)
                        : Task.FromResult(ErrorResultMapper.ToProblemResult(ChangeListingStatusErrors.InvalidRequest, httpContext)))
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Close a listing").WithName("CloseListing");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/review-request",
                RequestReviewAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Ask moderators to review a suspended listing again").WithName("RequestListingReview");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/withdraw",
                (string listingId, IAuthenticatedActorAccessor actorAccessor, ChangeListingStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
                    ChangeStatusAsync(listingId, ListingStatusChange.Withdraw, null, actorAccessor, useCase, httpContext, cancellationToken))
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Withdraw a listing waiting for review back to Draft").WithName("WithdrawListingFromReview");

        endpoints
            .MapPost(
                "/api/market/listings/{listingId}/confirm",
                (string listingId, IAuthenticatedActorAccessor actorAccessor, ChangeListingStatusUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
                    ChangeStatusAsync(listingId, ListingStatusChange.Confirm, null, actorAccessor, useCase, httpContext, cancellationToken))
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Confirm a published listing is still available").WithName("ConfirmListingAvailable");

        endpoints
            .MapDelete(
                "/api/market/listings/{listingId}",
                DeleteDraftListingAsync)
            .RequireMappedUserManagement()
            .WithTags("Listings").WithSummary("Delete a draft listing").WithName("DeleteDraftListing");

        return endpoints;
    }

    /// <summary>Deletes a draft. The expected version is passed as <c>?version=</c>.</summary>
    internal static async Task<IResult> DeleteDraftListingAsync(
        string listingId,
        string? version,
        IAuthenticatedActorAccessor actorAccessor,
        DeleteDraftListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            parsedListingId == Guid.Empty ||
            !long.TryParse(version, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long expectedVersion) ||
            expectedVersion <= 0)
        {
            return ErrorResultMapper.ToProblemResult(DeleteDraftListingErrors.InvalidRequest, httpContext);
        }

        Result result = await useCase.ExecuteAsync(
            parsedListingId,
            actorAccessor.GetRequiredUserId(),
            expectedVersion,
            cancellationToken);

        return result.IsSuccess
            ? Results.NoContent()
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    /// <summary>
    /// Whether publishing one of the actor's drafts now sends it to the moderators first (ADR-0108), so
    /// the portal can say so before the publisher presses the button (ADR-0109). With <c>listingId</c>, that draft (ADR-0313).
    /// </summary>
    internal static async Task<IResult> GetReviewBeforePublicationAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ReviewBeforePublicationPolicy policy,
        IMarketListingRepository listings,
        IPhotoCopyStore copies,
        HttpContext httpContext,
        Guid? listingId,
        CancellationToken cancellationToken)
    {
        Guid actor = actorAccessor.GetRequiredUserId();
        // Nobody asks about the listings of others.
        bool own = listingId is { } id && (await listings.FindByIdAsync(id, cancellationToken))?.PublisherUserId == actor;
        bool required = await policy.RequiresReviewAsync(actor, own ? listingId : null, cancellationToken);
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new ReviewBeforePublicationResponse(
            required,
            own
                ? [.. (await copies.ListOwnAsync([listingId!.Value], cancellationToken: cancellationToken)).Take(GetListingForModerationUseCase.CopiesLimit)
                    .Select(copy => new ModerationEndpointRouteBuilderExtensions.OwnPhotoCopyResponse(copy.OtherId, copy.Headline, copy.Status.ToString(), copy.TakenDown, copy.Photos))]
                : []));
    }

    /// <summary>The publisher of a suspended listing says it is fixed (ADR-0093).</summary>
    internal static async Task<IResult> RequestReviewAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        RequestListingReviewUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) || parsedListingId == Guid.Empty)
            return ErrorResultMapper.ToProblemResult(ModerationErrors.ListingNotFound, httpContext);

        Result result = await useCase.ExecuteAsync(parsedListingId, actorAccessor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> ChangeStatusAsync(
        string listingId,
        ListingStatusChange change,
        ListingClosureReason? reason,
        IAuthenticatedActorAccessor actorAccessor,
        ChangeListingStatusUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) || parsedListingId == Guid.Empty)
            return ErrorResultMapper.ToProblemResult(ChangeListingStatusErrors.InvalidRequest, httpContext);

        Result<long> result = await useCase.ExecuteAsync(
            parsedListingId,
            actorAccessor.GetRequiredUserId(),
            change,
            reason,
            cancellationToken);

        return result.IsSuccess
            ? Results.Ok(new UpdateMarketListingResponse(parsedListingId, result.Value))
            : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> CreateListingAsync(
        CreateMarketListingRequest request,
        IAuthenticatedActorAccessor actorAccessor,
        CreateListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            !Guid.TryParse(request.PropertyId, out Guid propertyId) ||
            propertyId == Guid.Empty)
        {
            return ErrorResultMapper.ToProblemResult(
                CreateListingErrors.InvalidPropertyIdentifier,
                httpContext);
        }

        Guid? chosenListingId = null;
        if (request.ListingId is not null)
        {
            if (!Guid.TryParse(request.ListingId, out Guid parsedListingId) || parsedListingId == Guid.Empty)
                return ErrorResultMapper.ToProblemResult(CreateListingErrors.InvalidListingIdentifier, httpContext);

            chosenListingId = parsedListingId;
        }

        Guid actorUserId = actorAccessor.GetRequiredUserId();

        Result<Guid> result = await useCase.ExecuteAsync(
            propertyId,
            actorUserId,
            chosenListingId,
            cancellationToken);

        if (result.IsSuccess)
        {
            Guid listingId = result.Value;

            return Results.Created(
                $"/api/market/listings/{listingId}",
                new CreateMarketListingResponse(
                    listingId,
                    MarketListing.InitialVersion));
        }

        return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> ListOwnedListingsAsync(
        IAuthenticatedActorAccessor actorAccessor,
        ListOwnedListingsUseCase useCase,
        IMarketPropertyRepository properties,
        ListingExpiryOptions expiry,
        IStaleListingQuery staleListings,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryParsePagination(
                httpContext.Request.Query,
                out int page,
                out int pageSize))
        {
            return ErrorResultMapper.ToProblemResult(
                ListOwnedListingsErrors.InvalidPagination,
                httpContext);
        }

        if (!TryParseFilter(httpContext.Request.Query, out OwnedListingFilter filter))
        {
            return ErrorResultMapper.ToProblemResult(
                ListOwnedListingsErrors.InvalidFilter,
                httpContext);
        }

        Guid actorUserId = actorAccessor.GetRequiredUserId();

        Result<OwnedListingPage> result =
            await useCase.ExecuteAsync(
                actorUserId,
                page,
                pageSize,
                filter,
                cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        MarketPaginationLinkHeader.Set(
            httpContext.Response,
            "/api/market/listings",
            result.Value.Page,
            result.Value.PageSize,
            result.Value.HasMore,
            httpContext.Request.Query);

        IReadOnlyDictionary<Guid, DateTimeOffset> confirmBy =
            await ConfirmByAsync(result.Value.Items, expiry, staleListings, timeProvider, cancellationToken);

        // Where each one is, and how large: the owner tells them apart by it, and the portal compares the price (ADR-0249).
        Dictionary<Guid, MarketPropertyEndpointRouteBuilderExtensions.MarketPropertyResponse> propertyById =
            (await properties.FindByIdsAsync([.. result.Value.Items.Select(listing => listing.SubjectReference.SubjectId)], cancellationToken))
                .Where(property => property.OwnerUserId == actorUserId)
                .ToDictionary(property => property.Id, MarketPropertyEndpointRouteBuilderExtensions.ToResponse);

        MarketListingResponse[] items = result.Value.Items
            .Select(listing => ToResponse(listing, confirmBy) with
            {
                Property = propertyById.GetValueOrDefault(listing.SubjectReference.SubjectId),
            })
            .ToArray();

        return Results.Ok(
            new MarketListingPageResponse(
                items,
                result.Value.Page,
                result.Value.PageSize,
                result.Value.HasMore,
                result.Value.Total,
                result.Value.StatusCounts.ToDictionary(count => count.Key.ToString(), count => count.Value),
                result.Value.FoundCounts.ToDictionary(count => count.Key.ToString(), count => count.Value),
                result.Value.AwaitingConfirmation));
    }

    internal static async Task<IResult> GetListingAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        GetListingUseCase useCase,
        ListingExpiryOptions expiry,
        IStaleListingQuery staleListings,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            parsedListingId == Guid.Empty)
        {
            return ErrorResultMapper.ToProblemResult(
                GetListingErrors.InvalidIdentifier,
                httpContext);
        }

        Guid actorUserId = actorAccessor.GetRequiredUserId();

        Result<MarketListing> result = await useCase.ExecuteAsync(
            parsedListingId,
            actorUserId,
            cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        IReadOnlyDictionary<Guid, DateTimeOffset> confirmBy =
            await ConfirmByAsync([result.Value], expiry, staleListings, timeProvider, cancellationToken);
        return Results.Ok(ToResponse(result.Value, confirmBy));
    }

    /// <summary>
    /// When each Published listing must be confirmed by so it is not paused (ADR-0110); empty while
    /// expiry is off. Featuring counts like a confirmation until it ends.
    /// </summary>
    private static async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ConfirmByAsync(
        IReadOnlyCollection<MarketListing> listings,
        ListingExpiryOptions expiry,
        IStaleListingQuery staleListings,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        MarketListing[] published = [.. listings.Where(listing => listing.Status == ListingStatus.Published && listing.ConfirmedAt is not null)];
        if (!expiry.Enabled || published.Length == 0)
            return new Dictionary<Guid, DateTimeOffset>();

        IReadOnlyDictionary<Guid, DateTimeOffset> featuredUntil =
            await staleListings.FindFeaturedUntilAsync([.. published.Select(listing => listing.Id)], cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();

        return published.ToDictionary(
            listing => listing.Id,
            listing => expiry.ConfirmBy(
                listing.ConfirmedAt,
                featuredUntil.TryGetValue(listing.Id, out DateTimeOffset until) ? until : null,
                listing.ConfirmationRequestedAt,
                now)!.Value);
    }

    internal static async Task<IResult> UpdateListingAsync(
        string listingId,
        JsonElement request,
        IAuthenticatedActorAccessor actorAccessor,
        UpdateListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            parsedListingId == Guid.Empty)
        {
            return ErrorResultMapper.ToProblemResult(
                UpdateListingErrors.InvalidIdentifier,
                httpContext);
        }

        if (!MarketListingUpdateRequestParser.TryParse(
                request,
                out UpdateListingPatch patch))
        {
            return ErrorResultMapper.ToProblemResult(
                UpdateListingErrors.InvalidPatch,
                httpContext);
        }

        Guid actorUserId = actorAccessor.GetRequiredUserId();

        Result<long> result = await useCase.ExecuteAsync(
            parsedListingId,
            actorUserId,
            patch,
            cancellationToken);

        if (result.IsSuccess)
        {
            return Results.Ok(
                new UpdateMarketListingResponse(
                    parsedListingId,
                    result.Value));
        }

        return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> PublishListingAsync(
        string listingId,
        IAuthenticatedActorAccessor actorAccessor,
        PublishListingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(listingId, out Guid parsedListingId) ||
            parsedListingId == Guid.Empty)
        {
            return ErrorResultMapper.ToProblemResult(
                PublishListingErrors.InvalidIdentifier,
                httpContext);
        }

        Guid actorUserId = actorAccessor.GetRequiredUserId();

        Result<ListingStatus> result = await useCase.ExecuteAsync(
            parsedListingId,
            actorUserId,
            cancellationToken);

        if (!result.IsSuccess)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        // 202: accepted, but a moderator publishes it later (ADR-0108).
        return result.Value == ListingStatus.PendingReview
            ? Results.Accepted()
            : Results.NoContent();
    }

    private static bool TryParsePagination(
        IQueryCollection query,
        out int page,
        out int pageSize) =>
        PaginationParser.TryParse(
            query,
            ListOwnedListingsUseCase.DefaultPage,
            ListOwnedListingsUseCase.DefaultPageSize,
            ListOwnedListingsUseCase.MaximumPageSize,
            out page,
            out pageSize);

    private static bool TryParseFilter(IQueryCollection query, out OwnedListingFilter filter)
    {
        filter = new OwnedListingFilter();
        if (query["status"].Count > 1 || query["q"].Count > 1)
            return false;

        // Not a status of its own: published or paused listings that the owner should confirm (ADR-0163).
        if (string.Equals(query["status"].ToString(), "AwaitingConfirmation", StringComparison.OrdinalIgnoreCase))
        {
            filter = new OwnedListingFilter(Text: query["q"].ToString(), AwaitingConfirmation: true);
            return true;
        }

        ListingStatus? status = null;
        if (query["status"].ToString() is { Length: > 0 } name)
        {
            // Names only: Enum.TryParse alone would accept numbers too.
            if (!Enum.GetNames<ListingStatus>().Contains(name, StringComparer.OrdinalIgnoreCase))
                return false;
            status = Enum.Parse<ListingStatus>(name, ignoreCase: true);
        }

        filter = new OwnedListingFilter(status, query["q"].ToString());
        return true;
    }

    private static MarketListingResponse ToResponse(
        MarketListing listing,
        IReadOnlyDictionary<Guid, DateTimeOffset> confirmBy)
    {
        ArgumentNullException.ThrowIfNull(listing);

        return new MarketListingResponse(
            listing.Id,
            listing.Version,
            listing.Status.ToString(),
            new MarketListingSubjectResponse(
                listing.SubjectReference.SubjectId,
                listing.SubjectReference.SubjectType),
            listing.Context is { } context
                ? new MarketListingContextResponse(
                    context.PublishingRole.ToString(),
                    context.TransactionIntent.ToString())
                : null,
            listing.Headline?.Value,
            listing.Description?.Value,
            listing.Price is { } price
                ? new MarketListingPriceResponse(
                    price.IsOnRequest,
                    price.Amount?.Amount,
                    price.Amount?.Currency.Code,
                    price.RentPeriod?.ToString(),
                    price.IsNegotiable)
                : null,
            listing.AvailableFromDate?.Value,
            listing.Contact is { } contact
                ? new MarketListingContactOptionsResponse(contact.AllowCalls, contact.AllowWhatsApp)
                : null,
            listing.ClosureReason?.ToString(),
            listing.ModerationNote,
            listing.ReviewRequestedAt,
            listing.ConfirmedAt,
            listing.ExpiredAt,
            confirmBy.TryGetValue(listing.Id, out DateTimeOffset by) ? by : null,
            listing.ClosedAt,
            listing.ClosurePublicUntil);
    }



    internal sealed record CreateMarketListingRequest(
        string? PropertyId,
        string? ListingId = null);

    internal sealed record CreateMarketListingResponse(
        Guid ListingId,
        long Version);

    internal sealed record MarketListingResponse(
        Guid ListingId,
        long Version,
        string Status,
        MarketListingSubjectResponse Subject,
        MarketListingContextResponse? Context,
        string? Headline,
        string? Description,
        MarketListingPriceResponse? Price,
        DateOnly? AvailableFromDate,
        MarketListingContactOptionsResponse? Contact,
        string? ClosureReason,
        string? ModerationNote,
        DateTimeOffset? ReviewRequestedAt,
        DateTimeOffset? ConfirmedAt,
        DateTimeOffset? ExpiredAt,
        DateTimeOffset? ConfirmBy,
        DateTimeOffset? ClosedAt,
        DateTimeOffset? ClosurePublicUntil)
    {
        /// <summary>Only in the list of the owner's listings (ADR-0249).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public MarketPropertyEndpointRouteBuilderExtensions.MarketPropertyResponse? Property { get; init; }
    }

    internal sealed record CloseMarketListingRequest(
        string? Reason);

    internal sealed record MarketListingContactOptionsResponse(
        bool AllowCalls,
        bool AllowWhatsApp);

    internal sealed record MarketListingSubjectResponse(
        Guid SubjectId,
        string SubjectType);

    internal sealed record MarketListingContextResponse(
        string PublishingRole,
        string TransactionIntent);

    internal sealed record MarketListingPriceResponse(
        bool IsOnRequest,
        decimal? Amount,
        string? Currency,
        string? RentPeriod,
        bool IsNegotiable);

    internal sealed record MarketListingPageResponse(
        IReadOnlyCollection<MarketListingResponse> Items,
        int Page,
        int PageSize,
        bool HasMore,
        int Total,
        IReadOnlyDictionary<string, int> StatusCounts,
        IReadOnlyDictionary<string, int> FoundCounts,
        int AwaitingConfirmation);

    internal sealed record UpdateMarketListingResponse(
        Guid ListingId,
        long Version);

    internal sealed record ReviewBeforePublicationResponse(bool Required, IReadOnlyList<ModerationEndpointRouteBuilderExtensions.OwnPhotoCopyResponse> OwnCopies);
}
