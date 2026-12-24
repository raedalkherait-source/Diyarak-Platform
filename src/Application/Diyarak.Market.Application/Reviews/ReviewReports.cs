using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Reviews;

/// <summary>A review with its open reports, for moderators.</summary>
/// <param name="Review">The review and the name of the contractor or agency it is about.</param>
/// <param name="ReportCount">How many open reports it has.</param>
/// <param name="LatestReports">Its newest open reports, newest first, at most <see cref="MaximumReportsShown"/>.</param>
public sealed record ReportedReview(ReviewForModeration Review, int ReportCount, IReadOnlyList<ReviewReport> LatestReports)
{
    public const int MaximumReportsShown = 10;
}

public sealed record ReportedReviewPage(IReadOnlyList<ReportedReview> Items, bool HasMore);

public interface IReviewReportRepository
{
    public Task AddAsync(ReviewReport report, CancellationToken cancellationToken = default);

    public Task<int> CountRecentAsync(Guid reviewId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Deletes the open reports of a review and returns how many there were.</summary>
    public Task<int> DeleteByReviewAsync(Guid reviewId, CancellationToken cancellationToken = default);

    /// <summary>Reviews with open reports, the one reported longest ago first.</summary>
    public Task<ReportedReviewPage> ListReportedAsync(int skip, int take, CancellationToken cancellationToken = default);
}

public static class ReviewReportErrors
{
    public static readonly Error InvalidRequest = Error.Validation(
        "market.review_report.invalid_request",
        "The report is invalid.");

    public static readonly Error TooManyReports = Error.Conflict(
        "market.review_report.too_many_reports",
        "This review has already been reported many times recently.");

    public static readonly Error NoOpenReports = Error.Conflict(
        "moderation.review.no_open_reports",
        "The review has no open reports.");
}

/// <summary>Anyone can report a review, as for listings (ADR-0058).</summary>
public sealed class ReportReviewUseCase(
    IReviewRepository reviews,
    IReviewReportRepository reports,
    TimeProvider timeProvider)
{
    /// <summary>Caps stored reports per review per hour so a single review cannot flood the queue.</summary>
    public const int MaximumReportsPerReviewPerHour = 20;

    public async Task<Result<Guid>> ExecuteAsync(
        Guid reviewId,
        ReviewReportReason reason,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (reviewId == Guid.Empty || !Enum.IsDefined(reason) || comment?.Trim() is { Length: > ReviewReport.MaximumCommentLength })
            return Result.Failure<Guid>(ReviewReportErrors.InvalidRequest);

        if (await reviews.FindByIdAsync(reviewId, cancellationToken) is null)
            return Result.Failure<Guid>(ReviewErrors.NotFound);

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (await reports.CountRecentAsync(reviewId, now.AddHours(-1), cancellationToken) >= MaximumReportsPerReviewPerHour)
            return Result.Failure<Guid>(ReviewReportErrors.TooManyReports);

        var report = new ReviewReport(Guid.NewGuid(), reviewId, reason, comment, now);
        await reports.AddAsync(report, cancellationToken);
        return Result.Success(report.Id);
    }
}

/// <summary>Moderators read reported reviews, the one reported longest ago first.</summary>
public sealed class ListReportedReviewsUseCase(IReviewReportRepository reports)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ReportedReviewPage>> ExecuteAsync(
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage)
            return Result.Failure<ReportedReviewPage>(ReviewModerationErrors.InvalidRequest);

        return Result.Success(await reports.ListReportedAsync((page - 1) * PageSize, PageSize, cancellationToken));
    }
}

/// <summary>
/// Moderators keep a reported review. Its open reports are deleted, and the moderation log records
/// how many there were.
/// </summary>
public sealed class DismissReviewReportsUseCase(
    IReviewRepository reviews,
    IReviewReportRepository reports,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid reviewId,
        Guid moderatorUserId,
        CancellationToken cancellationToken = default)
    {
        if (reviewId == Guid.Empty || moderatorUserId == Guid.Empty)
            return Result.Failure(ReviewModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Review? review = await reviews.FindByIdAsync(reviewId, token);
                if (review is null)
                    return Result.Failure(ReviewErrors.NotFound);

                int dismissed = await reports.DeleteByReviewAsync(review.Id, token);
                if (dismissed == 0)
                    return Result.Failure(ReviewReportErrors.NoOpenReports);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        timeProvider.GetUtcNow(),
                        moderatorUserId,
                        ModerationLogAction.ReviewReportsDismissed,
                        ModerationLogSubject.Review,
                        review.Id,
                        details: string.Create(
                            CultureInfo.InvariantCulture,
                            $"reports={dismissed}; reviewedType={(review.SubjectType == ReviewSubjectType.Agency ? "agency" : "contractor")}; reviewedId={review.SubjectId}; rating={review.Rating}")),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}
