using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ReviewReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Moderator = Guid.NewGuid();

    private readonly Reviews _reviews = new();
    private readonly Reports _reports = new();
    private readonly RecordingModerationLog _log = new();
    private readonly StubMarketTransactionRunner _transactions = new();

    [Fact]
    public async Task Anyone_can_report_a_review_with_a_trimmed_comment()
    {
        Review review = AddReview(ReviewSubjectType.Contractor, 1);

        Result<Guid> result = await CreateReport().ExecuteAsync(review.Id, ReviewReportReason.PersonalInformation, "  فيه رقم هاتفي  ");

        Assert.True(result.IsSuccess);
        ReviewReport report = Assert.Single(_reports.Items);
        Assert.Equal(
            (result.Value, review.Id, ReviewReportReason.PersonalInformation, "فيه رقم هاتفي", Now),
            (report.Id, report.ReviewId, report.Reason, report.Comment, report.CreatedAt));
    }

    [Fact]
    public async Task Invalid_or_unknown_reports_are_refused()
    {
        Review review = AddReview(ReviewSubjectType.Agency, 2);
        ReportReviewUseCase report = CreateReport();

        Assert.Equal(ReviewReportErrors.InvalidRequest, (await report.ExecuteAsync(Guid.Empty, ReviewReportReason.Fake, null)).Error);
        Assert.Equal(ReviewReportErrors.InvalidRequest, (await report.ExecuteAsync(review.Id, (ReviewReportReason)99, null)).Error);
        Assert.Equal(
            ReviewReportErrors.InvalidRequest,
            (await report.ExecuteAsync(review.Id, ReviewReportReason.Other, new string('x', ReviewReport.MaximumCommentLength + 1))).Error);
        Assert.Equal(ReviewErrors.NotFound, (await report.ExecuteAsync(Guid.NewGuid(), ReviewReportReason.Fake, null)).Error);

        // Padding around a comment of the maximum length is not counted.
        Assert.True((await report.ExecuteAsync(review.Id, ReviewReportReason.Other, $"  {new string('x', ReviewReport.MaximumCommentLength)}  ")).IsSuccess);
        Assert.Single(_reports.Items);
    }

    [Fact]
    public async Task Reports_on_one_review_are_capped_per_hour()
    {
        Review review = AddReview(ReviewSubjectType.Agency, 1);
        for (int i = 0; i < ReportReviewUseCase.MaximumReportsPerReviewPerHour; i++)
            _reports.Items.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Abusive, null, Now.AddMinutes(-59)));

        Assert.Equal(ReviewReportErrors.TooManyReports, (await CreateReport().ExecuteAsync(review.Id, ReviewReportReason.Abusive, null)).Error);

        // Reports older than an hour no longer count.
        foreach (ReviewReport old in _reports.Items.ToArray())
        {
            _reports.Items.Remove(old);
            _reports.Items.Add(new ReviewReport(old.Id, old.ReviewId, old.Reason, null, Now.AddMinutes(-61)));
        }

        Assert.True((await CreateReport().ExecuteAsync(review.Id, ReviewReportReason.Abusive, null)).IsSuccess);
    }

    [Fact]
    public async Task Dismissing_deletes_the_reports_and_logs_how_many_there_were()
    {
        Guid contractorId = Guid.NewGuid();
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), contractorId, ReviewSubjectType.Contractor, 4, "عمل جيد", Now.AddDays(-2));
        _reviews.Items.Add(review);
        Review other = AddReview(ReviewSubjectType.Agency, 1);
        _reports.Items.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Fake, null, Now.AddHours(-3)));
        _reports.Items.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Abusive, "تعليق المبلّغ", Now.AddHours(-2)));
        _reports.Items.Add(new ReviewReport(Guid.NewGuid(), other.Id, ReviewReportReason.Fake, null, Now.AddHours(-1)));

        Result result = await CreateDismiss().ExecuteAsync(review.Id, Moderator);

        Assert.True(result.IsSuccess);
        Assert.Equal(other.Id, Assert.Single(_reports.Items).ReviewId);
        Assert.Equal(2, _reviews.Items.Count);
        Assert.Equal(1, _transactions.CallCount);
        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal(
            (ModerationLogAction.ReviewReportsDismissed, ModerationLogSubject.Review, review.Id, Moderator, Now, (string?)null),
            (entry.Action, entry.SubjectType, entry.SubjectId, entry.ModeratorUserId, entry.OccurredAt, entry.Note));
        Assert.Equal($"reports=2; reviewedType=contractor; reviewedId={contractorId}; rating=4", entry.Details);
    }

    [Fact]
    public async Task Dismissing_without_open_reports_or_review_changes_nothing()
    {
        Review review = AddReview(ReviewSubjectType.Agency, 5);
        DismissReviewReportsUseCase dismiss = CreateDismiss();

        Assert.Equal(ReviewReportErrors.NoOpenReports, (await dismiss.ExecuteAsync(review.Id, Moderator)).Error);
        Assert.Equal(ReviewErrors.NotFound, (await dismiss.ExecuteAsync(Guid.NewGuid(), Moderator)).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await dismiss.ExecuteAsync(Guid.Empty, Moderator)).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await dismiss.ExecuteAsync(review.Id, Guid.Empty)).Error);

        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task Moderators_page_through_reported_reviews_within_bounds()
    {
        var list = new ListReportedReviewsUseCase(_reports);

        Assert.True((await list.ExecuteAsync(1)).IsSuccess);
        Assert.Equal((0, ListReportedReviewsUseCase.PageSize), _reports.LastListCall);
        Assert.True((await list.ExecuteAsync(2)).IsSuccess);
        Assert.Equal((ListReportedReviewsUseCase.PageSize, ListReportedReviewsUseCase.PageSize), _reports.LastListCall);

        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await list.ExecuteAsync(0)).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await list.ExecuteAsync(ListReportedReviewsUseCase.MaximumPage + 1)).Error);
    }

    [Fact]
    public void A_report_needs_a_review_and_a_known_reason()
    {
        Assert.Throws<ArgumentException>(() => new ReviewReport(Guid.NewGuid(), Guid.Empty, ReviewReportReason.Fake, null, Now));
        Assert.Throws<ArgumentException>(() => new ReviewReport(Guid.Empty, Guid.NewGuid(), ReviewReportReason.Fake, null, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReviewReport(Guid.NewGuid(), Guid.NewGuid(), (ReviewReportReason)0, null, Now));
        Assert.Throws<ArgumentException>(() => new ReviewReport(Guid.NewGuid(), Guid.NewGuid(), ReviewReportReason.Other, new string('x', 501), Now));
        Assert.Null(new ReviewReport(Guid.NewGuid(), Guid.NewGuid(), ReviewReportReason.Other, "   ", Now).Comment);
    }

    private Review AddReview(ReviewSubjectType subjectType, int rating)
    {
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), subjectType, rating, null, Now.AddDays(-1));
        _reviews.Items.Add(review);
        return review;
    }

    private ReportReviewUseCase CreateReport() => new(_reviews, _reports, new FakeTimeProvider(Now));

    private DismissReviewReportsUseCase CreateDismiss() => new(_reviews, _reports, _transactions, _log, new FakeTimeProvider(Now));

    private sealed class Reports : IReviewReportRepository
    {
        public List<ReviewReport> Items { get; } = [];

        public (int Skip, int Take) LastListCall { get; private set; }

        public Task AddAsync(ReviewReport report, CancellationToken cancellationToken = default)
        {
            Items.Add(report);
            return Task.CompletedTask;
        }

        public Task<int> CountRecentAsync(Guid reviewId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(report => report.ReviewId == reviewId && report.CreatedAt >= since));

        public Task<int> DeleteByReviewAsync(Guid reviewId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.RemoveAll(report => report.ReviewId == reviewId));

        public Task<ReportedReviewPage> ListReportedAsync(int skip, int take, CancellationToken cancellationToken = default)
        {
            LastListCall = (skip, take);
            return Task.FromResult(new ReportedReviewPage([], false));
        }
    }

    private sealed class Reviews : IReviewRepository
    {
        public List<Review> Items { get; } = [];

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Find(review => review.Id == id));

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Find(review => review.AuthorUserId == authorUserId && review.SubjectId == subjectId));

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Review>>([.. Items.Where(review => review.SubjectId == subjectId).Skip(offset).Take(take)]);

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult<(double Average, int Count)?>(null);

        public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(review => review.AuthorUserId == authorUserId && review.CreatedAt > since));

        public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default)
        {
            Items.Add(review);
            return Task.FromResult(true);
        }

        public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Items.RemoveAll(review => review.Id == id);
            return Task.FromResult(true);
        }
    }
}
