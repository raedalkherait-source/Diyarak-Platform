using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Reviews;

public interface IReviewRepository
{
    public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default);

    /// <summary>What visitors see: without those of stopped accounts (ADR-0322).</summary>
    public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default);

    /// <summary>Of the same reviews.</summary>
    public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// How many reviews the author wrote since then and did not delete. Others that the author writes at the same moment wait until the
    /// transaction ends, so that they count this one (ADR-0324).
    /// </summary>
    public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns <see langword="false"/>, and keeps nothing, when the author already reviewed the subject. The caller has looked before, but
    /// two requests at the same moment both find nothing (ADR-0160).
    /// </summary>
    public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default);

    /// <summary>Stores the reply of a review, or that it has none. Returns <see langword="false"/> when the review is gone.</summary>
    public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="false"/> when the review is gone, also when that happens meanwhile (ADR-0161).</summary>
    public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public static class ReviewErrors
{
    public static readonly Error InvalidRequest = Error.Validation("market.review.invalid_request", "The review details are invalid.");
    public static readonly Error NotFound = Error.NotFound("market.review.not_found", "Review not found.");
    public static readonly Error AlreadyReviewed = Error.Conflict("market.review.already_reviewed", "لقد قمت بتقييم هذا المقاول/المكتب مسبقاً.");
    public static readonly Error TooManyToday = Error.Conflict("market.review.too_many_today", "This account has written many reviews within a day.");
    public static readonly Error CannotReviewOwnProfile = Error.Validation("market.review.cannot_review_own", "لا يمكنك تقييم ملفك الشخصي.");
    public static readonly Error SubjectNotFound = Error.NotFound("market.review.subject_not_found", "The contractor or agency was not found.");
}

public sealed record CreateReviewCommand(Guid SubjectId, ReviewSubjectType SubjectType, int Rating, string? Comment);

public sealed record SubjectRating(double Average, int Count);

public sealed class CreateReviewUseCase(
    IReviewRepository reviews,
    IContractorRepository contractors,
    IAgencyRepository agencies,
    TimeProvider timeProvider,
    IMarketTransactionRunner transactions,
    IPublishingStopStore? stops = null,
    IOwnerNoticeOutbox? notices = null)
{
    /// <summary>Nobody has dealt with that many agencies and contractors in a day. Whoever reviews all of them has not (ADR-0324).</summary>
    public const int MaximumPerDay = 5;

    public async Task<Result<Review>> ExecuteAsync(
        Guid authorUserId,
        CreateReviewCommand command,
        CancellationToken cancellationToken = default)
    {
        // Whoever may publish nothing says nothing about others either (ADR-0322).
        if (stops is not null && await stops.FindAsync(authorUserId, cancellationToken) is not null)
            return Result.Failure<Review>(PublishingStopErrors.Stopped);

        Guid subjectOwnerUserId;

        if (command.SubjectType == ReviewSubjectType.Contractor)
        {
            var contractor = await contractors.FindByIdAsync(command.SubjectId, cancellationToken);
            if (contractor is null || !contractor.IsPublished)
                return Result.Failure<Review>(ReviewErrors.SubjectNotFound);
            subjectOwnerUserId = contractor.OwnerUserId;
        }
        else if (command.SubjectType == ReviewSubjectType.Agency)
        {
            var agency = await agencies.FindByIdAsync(command.SubjectId, cancellationToken);
            if (agency is not { IsPublic: true })
                return Result.Failure<Review>(ReviewErrors.SubjectNotFound);
            subjectOwnerUserId = agency.OwnerUserId;
        }
        else
        {
            return Result.Failure<Review>(ReviewErrors.InvalidRequest);
        }

        if (authorUserId == subjectOwnerUserId)
            return Result.Failure<Review>(ReviewErrors.CannotReviewOwnProfile);

        var existing = await reviews.FindByAuthorAndSubjectAsync(authorUserId, command.SubjectId, cancellationToken);
        if (existing is not null)
            return Result.Failure<Review>(ReviewErrors.AlreadyReviewed);

        Review review;
        try
        {
            review = Review.Create(
                Guid.NewGuid(), authorUserId,
                command.SubjectId, command.SubjectType,
                command.Rating, command.Comment,
                timeProvider.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return Result.Failure<Review>(ReviewErrors.InvalidRequest);
        }

        return await transactions.ExecuteAsync<Review>(
            async token =>
            {
                if (await reviews.HoldAndCountByAuthorAsync(authorUserId, review.CreatedAt.AddDays(-1), token) >= MaximumPerDay)
                    return Result.Failure<Review>(ReviewErrors.TooManyToday);

                if (!await reviews.TryAddAsync(review, token))
                    return Result.Failure<Review>(ReviewErrors.AlreadyReviewed);

                // An owner who does not open the site would not learn of it (ADR-0325).
                if (notices is not null)
                {
                    await notices.RecordAsync(
                        review.Id,
                        review.SubjectType == ReviewSubjectType.Agency ? OwnerNoticeKind.AgencyReviewed : OwnerNoticeKind.ContractorReviewed,
                        review.CreatedAt,
                        token);
                }

                return Result.Success(review);
            },
            cancellationToken);
    }
}

public sealed class DeleteReviewUseCase(IReviewRepository reviews)
{
    public async Task<Result> ExecuteAsync(
        Guid authorUserId,
        Guid reviewId,
        CancellationToken cancellationToken = default)
    {
        var review = await reviews.FindByIdAsync(reviewId, cancellationToken);
        if (review is null || review.AuthorUserId != authorUserId)
            return Result.Failure(ReviewErrors.NotFound);

        return await reviews.TryDeleteAsync(reviewId, cancellationToken)
            ? Result.Success()
            : Result.Failure(ReviewErrors.NotFound);
    }
}

/// <summary>
/// The owner of a contractor or an agency answers a review of it in public, changes the answer or takes it back (ADR-0256). To everybody
/// else the review is not there.
/// </summary>
public sealed class ReplyToReviewUseCase(
    IReviewRepository reviews,
    IContractorRepository contractors,
    IAgencyRepository agencies,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null)
{
    /// <param name="ownerUserId">Who answers.</param>
    /// <param name="reviewId">The review.</param>
    /// <param name="text">The answer, or <see langword="null"/> to take it back.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<Result> ExecuteAsync(Guid ownerUserId, Guid reviewId, string? text, CancellationToken cancellationToken = default)
    {
        Review? review = await reviews.FindByIdAsync(reviewId, cancellationToken);
        Guid? owner = review?.SubjectType switch
        {
            ReviewSubjectType.Contractor => (await contractors.FindByIdAsync(review.SubjectId, cancellationToken))?.OwnerUserId,
            ReviewSubjectType.Agency => (await agencies.FindByIdAsync(review.SubjectId, cancellationToken))?.OwnerUserId,
            _ => null,
        };
        if (review is null || owner != ownerUserId) return Result.Failure(ReviewErrors.NotFound);
        if (text is not null && stops is not null && await stops.FindAsync(ownerUserId, cancellationToken) is not null)
            return Result.Failure(PublishingStopErrors.Stopped);

        try
        {
            if (text is null) review.RemoveReply();
            else review.SetReply(text, timeProvider.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return Result.Failure(ReviewErrors.InvalidRequest);
        }

        return await reviews.TrySaveReplyAsync(review, cancellationToken) ? Result.Success() : Result.Failure(ReviewErrors.NotFound);
    }
}

/// <summary>What somebody signed in has to do with the reviews of a contractor or an agency.</summary>
/// <param name="IsOwner">Nobody reviews their own profile.</param>
/// <param name="Review">Their review, when they wrote one.</param>
public sealed record OwnReview(bool IsOwner, Review? Review);

/// <summary>Finds what the page shows somebody signed in instead of an empty form (ADR-0255).</summary>
public sealed class FindOwnReviewUseCase(
    IReviewRepository reviews,
    IContractorRepository contractors,
    IAgencyRepository agencies)
{
    public async Task<OwnReview> ExecuteAsync(Guid userId, Guid subjectId, CancellationToken cancellationToken = default)
    {
        Review? review = await reviews.FindByAuthorAndSubjectAsync(userId, subjectId, cancellationToken);
        if (review is not null) return new OwnReview(false, review);

        Guid? owner = (await contractors.FindByIdAsync(subjectId, cancellationToken))?.OwnerUserId
            ?? (await agencies.FindByIdAsync(subjectId, cancellationToken))?.OwnerUserId;
        return new OwnReview(owner == userId, null);
    }
}

public sealed class ListSubjectReviewsUseCase(IReviewRepository reviews)
{
    private const int PageSize = 20;
    private const int LastPage = 1000;

    public async Task<Result<IReadOnlyList<Review>>> ExecuteAsync(
        Guid subjectId,
        int page,
        CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, LastPage);
        int offset = (page - 1) * PageSize;
        var items = await reviews.ListBySubjectAsync(subjectId, offset, PageSize + 1, cancellationToken);
        return Result<IReadOnlyList<Review>>.Success(items);
    }
}

public sealed class GetSubjectRatingUseCase(IReviewRepository reviews)
{
    public async Task<Result<SubjectRating>> ExecuteAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default)
    {
        var avg = await reviews.GetSubjectAverageAsync(subjectId, cancellationToken);
        return Result<SubjectRating>.Success(
            avg.HasValue
                ? new SubjectRating(avg.Value.Average, avg.Value.Count)
                : new SubjectRating(0, 0));
    }
}
