using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ReviewTests
{
    private static readonly Guid AuthorUserId = Guid.NewGuid();
    private static readonly Guid ContractorOwnerUserId = Guid.NewGuid();

    private static CreateReviewCommand ValidCommand(Guid subjectId) => new(
        subjectId,
        ReviewSubjectType.Contractor,
        5,
        "عمل ممتاز");

    private static Contractor CreatePublishedContractor(Guid ownerUserId)
    {
        var contractor = Contractor.Create(
            Guid.NewGuid(), ownerUserId,
            "أحمد للمقاولات", null, "Damascus", null,
            ContractorSpecialty.GeneralConstruction, "+963912345678",
            DateTimeOffset.UtcNow);
        contractor.Publish();
        return contractor;
    }

    [Fact]
    public async Task Create_review_succeeds()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);

        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());

        Result<Review> result = await useCase.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Rating);
        Assert.Equal("عمل ممتاز", result.Value.Comment);
        Assert.Single(reviewRepo.Items);
    }

    [Fact]
    public async Task A_stopped_account_writes_neither_reviews_nor_answers_but_takes_answers_back()
    {
        var contractorRepo = new InMemoryContractorRepo();
        Contractor contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);
        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var stops = new InMemoryPublishingStops();
        stops.Stops[AuthorUserId] = new PublishingStop(AuthorUserId, clock.GetUtcNow(), "احتيال");
        var create = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner(), stops);
        var reply = new ReplyToReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, stops);

        Assert.Equal(PublishingStopErrors.Stopped, (await create.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id))).Error);
        Assert.Empty(reviewRepo.Items);

        stops.Stops.Clear();
        Review review = (await create.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id))).Value;
        stops.Stops[ContractorOwnerUserId] = new PublishingStop(ContractorOwnerUserId, clock.GetUtcNow(), "احتيال");
        Assert.Equal(PublishingStopErrors.Stopped, (await reply.ExecuteAsync(ContractorOwnerUserId, review.Id, "شكراً")).Error);
        Assert.True((await reply.ExecuteAsync(ContractorOwnerUserId, review.Id, null)).IsSuccess);
    }

    [Fact]
    public async Task An_account_writes_five_reviews_a_day_and_deleted_ones_do_not_count()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());

        for (int count = 0; count < CreateReviewUseCase.MaximumPerDay; count++)
            Assert.True((await WriteAsync(AuthorUserId)).IsSuccess);
        Assert.Equal(ReviewErrors.TooManyToday, (await WriteAsync(AuthorUserId)).Error);
        Assert.True((await WriteAsync(Guid.NewGuid())).IsSuccess);

        reviewRepo.Items.RemoveAt(0);
        Assert.True((await WriteAsync(AuthorUserId)).IsSuccess);
        Assert.Equal(ReviewErrors.TooManyToday, (await WriteAsync(AuthorUserId)).Error);
        clock.Advance(TimeSpan.FromDays(1));
        Assert.True((await WriteAsync(AuthorUserId)).IsSuccess);

        async Task<Result<Review>> WriteAsync(Guid author)
        {
            Contractor contractor = CreatePublishedContractor(Guid.NewGuid());
            await contractorRepo.TryAddAsync(contractor);
            return await useCase.ExecuteAsync(author, ValidCommand(contractor.Id));
        }
    }

    [Fact]
    public async Task Create_fails_already_reviewed()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);

        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());

        await useCase.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id));
        Result<Review> second = await useCase.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id));

        Assert.True(second.IsFailure);
        Assert.Equal("market.review.already_reviewed", second.Error.Code);
    }

    [Fact]
    public async Task Create_fails_own_profile()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);

        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());

        Result<Review> result = await useCase.ExecuteAsync(ContractorOwnerUserId, ValidCommand(contractor.Id));

        Assert.True(result.IsFailure);
        Assert.Equal("market.review.cannot_review_own", result.Error.Code);
    }

    [Fact]
    public async Task Create_fails_subject_not_found()
    {
        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateReviewUseCase(reviewRepo, new InMemoryContractorRepo(), new InMemoryAgencyRepo(), clock, new DirectRunner());

        Result<Review> result = await useCase.ExecuteAsync(AuthorUserId, ValidCommand(Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal("market.review.subject_not_found", result.Error.Code);
    }

    [Fact]
    public async Task Delete_review_succeeds()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);

        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());
        var deleteUseCase = new DeleteReviewUseCase(reviewRepo);

        Result<Review> created = await createUseCase.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id));
        Result deleteResult = await deleteUseCase.ExecuteAsync(AuthorUserId, created.Value.Id);

        Assert.True(deleteResult.IsSuccess);
        Assert.Empty(reviewRepo.Items);
    }

    [Fact]
    public async Task Delete_fails_not_author()
    {
        var contractorRepo = new InMemoryContractorRepo();
        var contractor = CreatePublishedContractor(ContractorOwnerUserId);
        await contractorRepo.TryAddAsync(contractor);

        var reviewRepo = new InMemoryReviewRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateReviewUseCase(reviewRepo, contractorRepo, new InMemoryAgencyRepo(), clock, new DirectRunner());
        var deleteUseCase = new DeleteReviewUseCase(reviewRepo);

        Result<Review> created = await createUseCase.ExecuteAsync(AuthorUserId, ValidCommand(contractor.Id));
        Result deleteResult = await deleteUseCase.ExecuteAsync(Guid.NewGuid(), created.Value.Id);

        Assert.True(deleteResult.IsFailure);
        Assert.Equal("market.review.not_found", deleteResult.Error.Code);
    }

    [Fact]
    public void Domain_validates_rating_range()
    {
        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), AuthorUserId, Guid.NewGuid(),
                ReviewSubjectType.Contractor, 0, null, DateTimeOffset.UtcNow));

        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), AuthorUserId, Guid.NewGuid(),
                ReviewSubjectType.Contractor, 6, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Domain_validates_comment_length()
    {
        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), AuthorUserId, Guid.NewGuid(),
                ReviewSubjectType.Contractor, 4, new string('أ', 1001), DateTimeOffset.UtcNow));
    }

    private sealed class DirectRunner : IMarketTransactionRunner
    {
        public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) => operation(cancellationToken);

        public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) => operation(cancellationToken);
    }

    internal sealed class InMemoryReviewRepo : IReviewRepository
    {
        public List<Review> Items { get; } = [];

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(r => r.Id == id));

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(r => r.AuthorUserId == authorUserId && r.SubjectId == subjectId));

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Review>>([.. Items.Where(r => r.SubjectId == subjectId).Skip(offset).Take(take)]);

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken ct = default)
        {
            var subjectReviews = Items.Where(r => r.SubjectId == subjectId).ToList();
            if (subjectReviews.Count == 0)
                return Task.FromResult<(double Average, int Count)?>(null);
            return Task.FromResult<(double Average, int Count)?>((subjectReviews.Average(r => r.Rating), subjectReviews.Count));
        }

        public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(review => review.AuthorUserId == authorUserId && review.CreatedAt > since));

        public Task<bool> TryAddAsync(Review review, CancellationToken ct = default) { Items.Add(review); return Task.FromResult(true); }

        public Task<bool> TryDeleteAsync(Guid id, CancellationToken ct = default) { Items.RemoveAll(r => r.Id == id); return Task.FromResult(true); }
    }

    private sealed class InMemoryContractorRepo : IContractorRepository
    {
        public List<Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.Id == id));
        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.OwnerUserId == ownerUserId));
        public Task<bool> TryAddAsync(Contractor contractor, CancellationToken ct = default) { Items.Add(contractor); return Task.FromResult(true); }
        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken ct = default) =>
            Task.FromResult(true);
        public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>?>(true ? [] : null);
    }

    private sealed class InMemoryAgencyRepo : IAgencyRepository
    {
        public List<Agency> Items { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(a => a.Id == agencyId));
        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(a => a.OwnerUserId == ownerUserId));
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());
        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());
        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);
        public Task<bool> TryAddAsync(Agency agency, CancellationToken ct = default) { Items.Add(agency); return Task.FromResult(true); }
        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken ct = default) =>
            Task.FromResult(true);
    }
}
