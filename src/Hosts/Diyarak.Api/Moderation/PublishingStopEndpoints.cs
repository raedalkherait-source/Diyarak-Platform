using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>Moderators look at everything an account has published, and stop it from publishing (ADR-0310).</summary>
internal static class PublishingStopEndpoints
{
    internal static void MapPublishingStopEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/publishers/stopped", ListAsync).WithTags("Moderation").WithSummary("List accounts that may publish nothing").WithName("ListStoppedPublishers");
        group.MapGet("/publishers/{userId:guid}", GetAsync).WithTags("Moderation").WithSummary("Get what an account has published").WithName("GetPublisherForModeration");
        group.MapPost("/publishers/{userId:guid}/stop", StopAsync).WithTags("Moderation").WithSummary("Take down everything of an account, and let it publish nothing").WithName("StopPublishing");
        group.MapPost("/publishers/{userId:guid}/allow", AllowAsync).WithTags("Moderation").WithSummary("Let an account publish again").WithName("AllowPublishing");
    }

    private static async Task<IResult> ListAsync(IPublishingStopStore stops, HttpContext httpContext, CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new StoppedPublishersResponse(
            [.. (await stops.ListAsync(cancellationToken)).Select(item => new StoppedPublisherResponse(item.Stop.UserId, item.Email, item.Stop.StoppedAt, item.Stop.Reason))]));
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
            result.Value.IsModerator));
    }

    private static async Task<IResult> StopAsync(
        Guid userId,
        ModerationEndpointRouteBuilderExtensions.SuspendRequest? request,
        IAuthenticatedActorAccessor actor,
        StopPublishingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), request?.Note, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static async Task<IResult> AllowAsync(
        Guid userId,
        IAuthenticatedActorAccessor actor,
        AllowPublishingUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(userId, actor.GetRequiredUserId(), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    /// <summary>Also part of the owner's quota, so that their page says it.</summary>
    internal sealed record PublishingStopResponse(DateTimeOffset StoppedAt, string Reason);

    private sealed record StoppedPublisherResponse(Guid UserId, string? Email, DateTimeOffset StoppedAt, string Reason);

    private sealed record StoppedPublishersResponse(IReadOnlyList<StoppedPublisherResponse> Items);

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
        bool IsModerator);
}
