using Diyarak.Market.Application.Reviews;
using Microsoft.AspNetCore.OutputCaching;

namespace Diyarak.Api.Market;

public static class MarketReviewEndpointRouteBuilderExtensions
{
    /// <summary>The output cache policy of the public review routes.</summary>
    public const string CachePolicy = "PublicReviews";

    /// <summary>The output cache tag evicted whenever a review is added or deleted.</summary>
    public const string CacheTag = "reviews";

    public static IEndpointRouteBuilder MapMarketReviewEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet("/api/market/public/reviews", ListReviewsAsync).AllowAnonymous().CacheOutput(CachePolicy).WithTags("Reviews").WithSummary("List reviews for a subject").WithName("ListReviews");
        endpoints.MapGet("/api/market/public/reviews/rating", GetRatingAsync).AllowAnonymous().CacheOutput(CachePolicy).WithTags("Reviews").WithSummary("Get average rating for a subject").WithName("GetSubjectRating");

        endpoints.MapPost("/api/market/reviews", CreateAsync).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Submit a review").WithName("CreateReview");
        endpoints.MapGet("/api/market/reviews/mine", FindOwnAsync).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Get the caller's own review of a subject").WithName("GetOwnReview");
        endpoints.MapGet("/api/market/reviews/news", async (HttpContext http, IAuthenticatedActorAccessor actor, ListReviewNewsUseCase useCase, CancellationToken token) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await useCase.ExecuteAsync(actor.GetRequiredUserId(), token));
        }).RequireMappedUserManagement().WithTags("Reviews").WithSummary("List new reviews of the caller's profiles and new answers to their own reviews").WithName("ListReviewNews");
        endpoints.MapDelete("/api/market/reviews/{reviewId}", DeleteAsync).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Delete a review").WithName("DeleteReview");

        endpoints.MapPut("/api/market/reviews/{reviewId}/reply", (Guid reviewId, ReplyRequest request, HttpContext http, IAuthenticatedActorAccessor actor, ReplyToReviewUseCase useCase, IOutputCacheStore cache, CancellationToken token) =>
            ReplyAsync(reviewId, request.Text ?? string.Empty, http, actor, useCase, cache, token)).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Answer a review of the caller's profile, or change the answer").WithName("ReplyToReview");
        endpoints.MapDelete("/api/market/reviews/{reviewId}/reply", (Guid reviewId, HttpContext http, IAuthenticatedActorAccessor actor, ReplyToReviewUseCase useCase, IOutputCacheStore cache, CancellationToken token) =>
            ReplyAsync(reviewId, null, http, actor, useCase, cache, token)).RequireMappedUserManagement().WithTags("Reviews").WithSummary("Take the answer to a review back").WithName("DeleteReviewReply");

        return endpoints;
    }

    internal static async Task<IResult> ListReviewsAsync(
        Guid subjectId,
        int? page,
        ListSubjectReviewsUseCase useCase,
        CancellationToken cancellationToken)
    {
        int currentPage = Math.Max(1, page ?? 1);
        var result = await useCase.ExecuteAsync(subjectId, currentPage, cancellationToken);
        if (!result.IsSuccess) return Results.Problem(statusCode: 500);

        const int pageSize = 20;
        var items = result.Value;
        bool hasMore = items.Count > pageSize;
        var pageItems = hasMore ? items.Take(pageSize).ToArray() : items;

        return Results.Ok(new
        {
            items = pageItems.Select(ToReviewResponse).ToArray(),
            hasMore,
        });
    }

    internal static async Task<IResult> GetRatingAsync(
        Guid subjectId,
        HttpContext httpContext,
        GetSubjectRatingUseCase useCase,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(subjectId, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);

        return Results.Ok(new { average = result.Value.Average, count = result.Value.Count });
    }

    internal static async Task<IResult> CreateAsync(
        CreateReviewRequest request,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        CreateReviewUseCase useCase,
        IOutputCacheStore cache,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<ReviewSubjectType>(request.SubjectType, ignoreCase: true, out var subjectType))
            return Results.BadRequest(new { error = "Invalid subject type." });

        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var command = new CreateReviewCommand(request.SubjectId, subjectType, request.Rating, request.Comment);

        var result = await useCase.ExecuteAsync(actorUserId, command, cancellationToken);
        if (!result.IsSuccess)
        {
            return ErrorResultMapper.ToProblemResult(
                result.Error,
                httpContext,
                result.Error == ReviewErrors.TooManyToday ? StatusCodes.Status429TooManyRequests : null);
        }

        await cache.EvictByTagAsync(CacheTag, cancellationToken);

        return Results.Created($"/api/market/public/reviews?subjectId={result.Value.SubjectId}", new
        {
            id = result.Value.Id,
            rating = result.Value.Rating,
            comment = result.Value.Comment,
            createdAt = result.Value.CreatedAt,
        });
    }

    internal static async Task<IResult> FindOwnAsync(
        Guid subjectId,
        IAuthenticatedActorAccessor actorAccessor,
        FindOwnReviewUseCase useCase,
        CancellationToken cancellationToken)
    {
        OwnReview own = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), subjectId, cancellationToken);
        return Results.Ok(new { isOwner = own.IsOwner, review = own.Review is null ? null : ToReviewResponse(own.Review) });
    }

    internal static async Task<IResult> DeleteAsync(
        Guid reviewId,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        DeleteReviewUseCase useCase,
        IOutputCacheStore cache,
        CancellationToken cancellationToken)
    {
        Guid actorUserId = actorAccessor.GetRequiredUserId();
        var result = await useCase.ExecuteAsync(actorUserId, reviewId, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        await cache.EvictByTagAsync(CacheTag, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ReplyAsync(
        Guid reviewId,
        string? text,
        HttpContext httpContext,
        IAuthenticatedActorAccessor actorAccessor,
        ReplyToReviewUseCase useCase,
        IOutputCacheStore cache,
        CancellationToken cancellationToken)
    {
        var result = await useCase.ExecuteAsync(actorAccessor.GetRequiredUserId(), reviewId, text, cancellationToken);
        if (!result.IsSuccess) return ErrorResultMapper.ToProblemResult(result.Error, httpContext);
        await cache.EvictByTagAsync(CacheTag, cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Without the author: their id is the same in every review, and would tell anybody what else they wrote (ADR-0255).</summary>
    private static object ToReviewResponse(Review r) => new
    {
        id = r.Id,
        rating = r.Rating,
        comment = r.Comment,
        createdAt = r.CreatedAt,
        reply = r.Reply is null ? null : new { text = r.Reply.Text, createdAt = r.Reply.CreatedAt },
    };


    internal sealed record ReplyRequest(string? Text);

    internal sealed record CreateReviewRequest(Guid SubjectId, string SubjectType, int Rating, string? Comment);
}
