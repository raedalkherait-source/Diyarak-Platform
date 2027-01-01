using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Reviews;

/// <summary>A review with the name of the contractor or agency it is about, for moderators.</summary>
/// <param name="Review">The review.</param>
/// <param name="SubjectName">The reviewed contractor or agency, or null when it no longer exists.</param>
/// <param name="AuthorIsStopped">Whether visitors do not see it, because its author is stopped (ADR-0322).</param>
public sealed record ReviewForModeration(Review Review, string? SubjectName, bool AuthorIsStopped = false);

public sealed record ReviewModerationPage(IReadOnlyList<ReviewForModeration> Items, bool HasMore);

public interface IReviewModerationQuery
{
    /// <summary>Lists every review, newest first.</summary>
    public Task<ReviewModerationPage> ListRecentAsync(int skip, int take, CancellationToken cancellationToken = default);
}

public static class ReviewModerationErrors
{
    public static readonly Error InvalidRequest = Error.Validation(
        "moderation.review.invalid_request",
        "The review moderation request is invalid.");
}

/// <summary>Moderators read all reviews, newest first, to find abusive ones.</summary>
public sealed class ListReviewsForModerationUseCase(IReviewModerationQuery query)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ReviewModerationPage>> ExecuteAsync(
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage)
            return Result.Failure<ReviewModerationPage>(ReviewModerationErrors.InvalidRequest);

        return Result.Success(await query.ListRecentAsync((page - 1) * PageSize, PageSize, cancellationToken));
    }
}

/// <summary>
/// Moderators delete an abusive review. The reason is required and kept in the moderation log with
/// the reviewed contractor or agency and the rating; the review's text is not kept.
/// </summary>
public sealed class RemoveReviewUseCase(
    IReviewRepository reviews,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public const int MaximumNoteLength = 500;

    public async Task<Result> ExecuteAsync(
        Guid reviewId,
        Guid moderatorUserId,
        string? note,
        CancellationToken cancellationToken = default)
    {
        string? reason = note?.Trim();
        if (reviewId == Guid.Empty || moderatorUserId == Guid.Empty || string.IsNullOrEmpty(reason) || reason.Length > MaximumNoteLength)
            return Result.Failure(ReviewModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Review? review = await reviews.FindByIdAsync(reviewId, token);
                if (review is null)
                    return Result.Failure(ReviewErrors.NotFound);

                if (!await reviews.TryDeleteAsync(review.Id, token))
                    return Result.Failure(ReviewErrors.NotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        timeProvider.GetUtcNow(),
                        moderatorUserId,
                        ModerationLogAction.ReviewRemoved,
                        ModerationLogSubject.Review,
                        review.Id,
                        reason,
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"reviewedType={(review.SubjectType == ReviewSubjectType.Agency ? "agency" : "contractor")}; reviewedId={review.SubjectId}; rating={review.Rating}")),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>
/// Moderators delete what the owner answered and keep the review, so that an abusive answer does not cost the author theirs (ADR-0256).
/// The text is not kept in the log.
/// </summary>
public sealed class RemoveReviewReplyUseCase(
    IReviewRepository reviews,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid reviewId,
        Guid moderatorUserId,
        string? note,
        CancellationToken cancellationToken = default)
    {
        string? reason = note?.Trim();
        if (reviewId == Guid.Empty || moderatorUserId == Guid.Empty || string.IsNullOrEmpty(reason) || reason.Length > RemoveReviewUseCase.MaximumNoteLength)
            return Result.Failure(ReviewModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Review? review = await reviews.FindByIdAsync(reviewId, token);
                if (review?.Reply is null)
                    return Result.Failure(ReviewErrors.NotFound);

                review.RemoveReply();
                if (!await reviews.TrySaveReplyAsync(review, token))
                    return Result.Failure(ReviewErrors.NotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        timeProvider.GetUtcNow(),
                        moderatorUserId,
                        ModerationLogAction.ReviewReplyRemoved,
                        ModerationLogSubject.Review,
                        review.Id,
                        reason,
                        ModerationLogDetails(review)),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }

    private static string ModerationLogDetails(Review review) => string.Create(
        CultureInfo.InvariantCulture,
        $"reviewedType={(review.SubjectType == ReviewSubjectType.Agency ? "agency" : "contractor")}; reviewedId={review.SubjectId}; rating={review.Rating}");
}
