using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ReviewModerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Moderator = Guid.NewGuid();

    private readonly Reviews _reviews = new();
    private readonly RecordingModerationLog _log = new();
    private readonly StubMarketTransactionRunner _transactions = new();

    [Fact]
    public async Task Removing_deletes_the_review_and_logs_the_reason_without_its_text()
    {
        Guid agencyId = Guid.NewGuid();
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), agencyId, ReviewSubjectType.Agency, 1, "نص مسيء", Now.AddDays(-1));
        _reviews.Items.Add(review);

        Result result = await CreateRemove().ExecuteAsync(review.Id, Moderator, "  شتائم  ");

        Assert.True(result.IsSuccess);
        Assert.Empty(_reviews.Items);
        Assert.Equal(1, _transactions.CallCount);
        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal(
            (ModerationLogAction.ReviewRemoved, ModerationLogSubject.Review, review.Id, Moderator, Now, "شتائم"),
            (entry.Action, entry.SubjectType, entry.SubjectId, entry.ModeratorUserId, entry.OccurredAt, entry.Note));
        Assert.Equal($"reviewedType=agency; reviewedId={agencyId}; rating=1", entry.Details);
        Assert.DoesNotContain("نص مسيء", entry.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Removing_an_answer_keeps_the_review_and_logs_the_reason_without_the_text()
    {
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReviewSubjectType.Agency, 2, "تأخروا", Now.AddDays(-1));
        _reviews.Items.Add(review);
        var remove = new RemoveReviewReplyUseCase(_reviews, _transactions, _log, new FakeTimeProvider(Now));
        Assert.Equal(ReviewErrors.NotFound, (await remove.ExecuteAsync(review.Id, Moderator, "شتائم")).Error);

        review.SetReply("رد مسيء", Now);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(review.Id, Moderator, " ")).Error);
        Assert.True((await remove.ExecuteAsync(review.Id, Moderator, "شتائم")).IsSuccess);

        Assert.Null(Assert.Single(_reviews.Items).Reply);
        ModerationLogEntry entry = Assert.Single(_log.Entries);
        Assert.Equal((ModerationLogAction.ReviewReplyRemoved, review.Id, "شتائم"), (entry.Action, entry.SubjectId, entry.Note));
        Assert.DoesNotContain("رد مسيء", entry.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Contractor_reviews_are_logged_as_such()
    {
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReviewSubjectType.Contractor, 2, null, Now);
        _reviews.Items.Add(review);

        Assert.True((await CreateRemove().ExecuteAsync(review.Id, Moderator, "تقييم وهمي")).IsSuccess);

        Assert.StartsWith("reviewedType=contractor; ", Assert.Single(_log.Entries).Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_or_unknown_removals_change_nothing()
    {
        Review review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ReviewSubjectType.Agency, 3, null, Now);
        _reviews.Items.Add(review);
        RemoveReviewUseCase remove = CreateRemove();

        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(review.Id, Moderator, null)).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(review.Id, Moderator, "   ")).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(review.Id, Moderator, new string('x', RemoveReviewUseCase.MaximumNoteLength + 1))).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(review.Id, Guid.Empty, "سبب")).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await remove.ExecuteAsync(Guid.Empty, Moderator, "سبب")).Error);
        Assert.Equal(ReviewErrors.NotFound, (await remove.ExecuteAsync(Guid.NewGuid(), Moderator, "سبب")).Error);

        Assert.Single(_reviews.Items);
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public async Task Moderators_page_through_reviews_within_bounds()
    {
        var query = new Query();
        var list = new ListReviewsForModerationUseCase(query);

        Assert.True((await list.ExecuteAsync(1)).IsSuccess);
        Assert.Equal((0, ListReviewsForModerationUseCase.PageSize), query.LastCall);
        Assert.True((await list.ExecuteAsync(3)).IsSuccess);
        Assert.Equal((2 * ListReviewsForModerationUseCase.PageSize, ListReviewsForModerationUseCase.PageSize), query.LastCall);

        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await list.ExecuteAsync(0)).Error);
        Assert.Equal(ReviewModerationErrors.InvalidRequest, (await list.ExecuteAsync(ListReviewsForModerationUseCase.MaximumPage + 1)).Error);
    }

    private RemoveReviewUseCase CreateRemove() => new(_reviews, _transactions, _log, new FakeTimeProvider(Now));

    private sealed class Query : IReviewModerationQuery
    {
        public (int Skip, int Take) LastCall { get; private set; }

        public Task<ReviewModerationPage> ListRecentAsync(int skip, int take, CancellationToken cancellationToken = default)
        {
            LastCall = (skip, take);
            return Task.FromResult(new ReviewModerationPage([], false));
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
