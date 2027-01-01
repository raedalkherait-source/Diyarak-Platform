using Diyarak.Api.Market;
using Diyarak.Market.Application.Moderation;
using Microsoft.AspNetCore.OutputCaching;

namespace Diyarak.Api.Moderation;

/// <summary>Moderators look at everything an account has published, and stop it from publishing (ADR-0310).</summary>
internal static class PublishingStopEndpoints
{
    internal static void MapPublishingStopEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/publishers/stopped", ListAsync).WithTags("Moderation").WithSummary("List accounts that may publish nothing, and others with their numbers").WithName("ListStoppedPublishers");
        group.MapGet("/publishers/{userId:guid}", GetAsync).WithTags("Moderation").WithSummary("Get what an account has published").WithName("GetPublisherForModeration");
        group.MapPost("/publishers/{userId:guid}/stop", StopAsync).WithTags("Moderation").WithSummary("Take down everything of an account, and let it publish nothing").WithName("StopPublishing");
        group.MapPost("/publishers/{userId:guid}/allow", AllowAsync).WithTags("Moderation").WithSummary("Let an account publish again").WithName("AllowPublishing");
        group.MapPost("/publishers/{userId:guid}/clear-number", ClearNumberAsync).WithTags("Moderation").WithSummary("Say that an account with the number of a stopped one is somebody else").WithName("ClearStoppedNumber");
    }

    private static async Task<IResult> ListAsync(IPublishingStopStore stops, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new StoppedPublishersResponse(
            [.. (await stops.ListAsync(cancellationToken)).Select(item => new StoppedPublisherResponse(item.Stop.UserId, item.Email, item.Stop.StoppedAt, item.Stop.Reason))],
            await stops.ListReusedNumbersAsync(cancellationToken)));
    }

    private static async Task<IResult> GetAsync(Guid userId, GetPublisherForModeratorsUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";

        Result<PublisherForModerators> result = await useCase.ExecuteAsync(userId, cancellationToken);
        if (result.IsFailure)
            return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        PublisherAccount account = result.Value.Account;
        return Results.Ok(new PublisherResponse(
            account.UserId,
            account.Email.Value,
            account.CreatedAt,
            account.ListingCounts.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value),
            [.. account.Listings.Select(listing => new PublisherListingResponse(listing.Id, listing.Headline, listing.Status.ToString()))],
            account.Agency,
            account.Contractor,
            account.Stop is { } stop ? new PublishingStopResponse(stop.StoppedAt, stop.Reason) : null,
            account.Restorable,
            account.Reviews,
            [.. account.LatestReviews.Select(ModerationEndpointRouteBuilderExtensions.ModerationReviewResponse.From)],
            result.Value.IsModerator,
            [.. account.SameNumber.Select(item => new StoppedPublisherResponse(item.Stop.UserId, item.Email, item.Stop.StoppedAt, item.Stop.Reason))]));
    }

    private static async Task<IResult> StopAsync(
        Guid userId,
        ModerationEndpointRouteBuilderExtensions.SuspendRequest? request,
        IAuthenticatedActorAccessor actor,
        StopPublishingUseCase useCase,
        IOutputCacheStore cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), request?.Note, cancellationToken);
        // The reviews of the account are gone, or back (ADR-0322).
        await cache.EvictByTagAsync(MarketReviewEndpointRouteBuilderExtensions.CacheTag, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static async Task<IResult> AllowAsync(
        Guid userId,
        AllowPublishingRequest? request,
        IAuthenticatedActorAccessor actor,
        AllowPublishingUseCase useCase,
        IOutputCacheStore cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), request?.Restore == true, cancellationToken);
        // The reviews of the account are gone, or back (ADR-0322).
        await cache.EvictByTagAsync(MarketReviewEndpointRouteBuilderExtensions.CacheTag, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static async Task<IResult> ClearNumberAsync(
        Guid userId,
        IAuthenticatedActorAccessor actor,
        ClearNumberUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    /// <param name="Restore">Whether the stop was a mistake, and its listings come back (ADR-0321).</param>
    internal sealed record AllowPublishingRequest(bool? Restore);

    /// <summary>Also part of the owner's quota, so that their page says it.</summary>
    internal sealed record PublishingStopResponse(DateTimeOffset StoppedAt, string Reason);

    private sealed record StoppedPublisherResponse(Guid UserId, string? Email, DateTimeOffset StoppedAt, string Reason);

    private sealed record StoppedPublishersResponse(IReadOnlyList<StoppedPublisherResponse> Items, IReadOnlyList<ReusedNumber> ReusedNumbers);

    private sealed record PublisherListingResponse(Guid ListingId, string? Headline, string Status);

    private sealed record PublisherResponse(
        Guid UserId,
        string Email,
        DateTimeOffset CreatedAt,
        IReadOnlyDictionary<string, int> ListingCounts,
        IReadOnlyList<PublisherListingResponse> Listings,
        PublisherPage? Agency,
        PublisherPage? Contractor,
        PublishingStopResponse? Stop,
        int Restorable,
        int Reviews,
        IReadOnlyList<ModerationEndpointRouteBuilderExtensions.ModerationReviewResponse> LatestReviews,
        bool IsModerator,
        IReadOnlyList<StoppedPublisherResponse> SameNumber);
}
