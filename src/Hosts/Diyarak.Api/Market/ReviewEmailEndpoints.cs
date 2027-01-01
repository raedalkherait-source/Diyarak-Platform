using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application.Reviews;

namespace Diyarak.Api.Market;

/// <summary>Whether the owner of a page hears of new reviews by email (ADR-0326).</summary>
internal static class ReviewEmailEndpoints
{
    internal const string Path = "/api/market/review-emails";

    internal const string StopPath = "/api/market/public/review-emails/stop";

    internal static IEndpointRouteBuilder MapReviewEmailEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, GetAsync).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Get whether new reviews are emailed to me").WithName("GetReviewEmails");
        endpoints.MapPut(Path, SetAsync).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Turn emails about new reviews on or off").WithName("SetReviewEmails");
        endpoints.MapPost(StopPath, StopAsync).AllowAnonymous().WithTags("Reviews").WithSummary("Stop emails about reviews with the link from one of them").WithName("StopReviewEmails");
        return endpoints;
    }

    internal static async Task<IResult> GetAsync(
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        GetReviewEmailsUseCase useCase,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), cancellationToken));
    }

    internal static async Task<IResult> SetAsync(
        SetReviewEmailsRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        SetReviewEmailsUseCase useCase,
        CancellationToken cancellationToken)
    {
        if (request.Enabled is not { } enabled)
            return ErrorResultMapper.ToProblemResult(InvalidRequest, httpContext);

        Result result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), enabled, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    internal static async Task<IResult> StopAsync(
        StopReviewEmailsRequest? request,
        AlertStopTokens tokens,
        SetReviewEmailsUseCase useCase,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await useCase.ExecuteAsync(tokens.Read(request?.Token, StoppableEmail.Reviews) ?? Guid.Empty, enabled: false, cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ErrorResultMapper.ToProblemResult(result.Error, httpContext);
    }

    private static Error InvalidRequest { get; } =
        Error.Validation("market.review_emails.invalid_request", "Say whether emails about reviews are enabled.");

    internal sealed record SetReviewEmailsRequest(bool? Enabled);

    internal sealed record StopReviewEmailsRequest(string? Token);
}
