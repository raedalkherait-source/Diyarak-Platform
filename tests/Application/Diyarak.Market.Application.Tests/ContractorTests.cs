using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ContractorTests
{
    private static readonly Guid OwnerUserId = Guid.NewGuid();

    private static SaveContractorCommand ValidCommand() => new(
        "أحمد للمقاولات",
        "بناء وترميم جميع أنواع العقارات",
        "Damascus",
        "المزة",
        ContractorSpecialty.GeneralConstruction,
        "+963912345678");

    [Fact]
    public async Task Create_succeeds()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateContractorUseCase(repo, clock);

        Result<Contractor> result = await useCase.ExecuteAsync(OwnerUserId, ValidCommand());

        Assert.True(result.IsSuccess);
        Assert.Equal("أحمد للمقاولات", result.Value.Name);
        Assert.False(result.Value.IsPublished);
        Assert.Single(repo.Items);
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("aleppo")]
    [InlineData("3")]
    [InlineData("Damascus, Aleppo")]
    [InlineData("")]
    public async Task Only_known_governorates_are_accepted(string governorate)
    {
        var repo = new InMemoryContractorRepo();
        var create = new CreateContractorUseCase(repo, new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.Equal(ContractorErrors.InvalidRequest, (await create.ExecuteAsync(OwnerUserId, ValidCommand() with { Governorate = governorate })).Error);

        Contractor created = (await create.ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        Assert.Equal(
            ContractorErrors.InvalidRequest,
            (await new UpdateContractorUseCase(repo, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System).ExecuteAsync(OwnerUserId, created.Id, created.Version, ValidCommand() with { Governorate = governorate })).Error);
    }

    [Fact]
    public async Task Create_fails_duplicate()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var useCase = new CreateContractorUseCase(repo, clock);

        await useCase.ExecuteAsync(OwnerUserId, ValidCommand());
        Result<Contractor> second = await useCase.ExecuteAsync(OwnerUserId, ValidCommand());

        Assert.True(second.IsFailure);
        Assert.Equal("market.contractor.already_exists", second.Error.Code);
    }

    [Fact]
    public async Task Update_changes_name()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateContractorUseCase(repo, clock);
        var updateUseCase = new UpdateContractorUseCase(repo, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);

        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        var updatedCmd = ValidCommand() with { Name = "خالد للمقاولات" };

        Result<Contractor> updated = await updateUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, updatedCmd);

        Assert.True(updated.IsSuccess);
        Assert.Equal("خالد للمقاولات", updated.Value.Name);
    }

    [Fact]
    public async Task Publish_and_unpublish()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateContractorUseCase(repo, clock);
        var toggleUseCase = Toggle(repo);

        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());

        Result<Contractor> published = await toggleUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, true);
        Assert.True(published.IsSuccess);
        Assert.True(repo.Items.Single().IsPublished);

        Result<Contractor> unpublished = await toggleUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 2, false);
        Assert.True(unpublished.IsSuccess);
        Assert.False(repo.Items.Single().IsPublished);
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.NewPublishers)]
    [InlineData(ReviewBeforePublicationMode.All)]
    public async Task Only_the_first_publication_waits_for_moderators(ReviewBeforePublicationMode mode)
    {
        var repo = new InMemoryContractorRepo();
        var toggle = Toggle(repo, mode);
        var update = new UpdateContractorUseCase(repo, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);
        Guid id = (await new CreateContractorUseCase(repo, TimeProvider.System).ExecuteAsync(OwnerUserId, ValidCommand())).Value.Id;
        Contractor Stored() => repo.Items.Single();
        Task<Result<Contractor>> PublishAsync(bool publish) => toggle.ExecuteAsync(OwnerUserId, id, Stored().Version, publish);

        // Sent, taken back, and sent again.
        Contractor sent = (await PublishAsync(true)).Value;
        Assert.Equal((false, true, false), (sent.IsPublished, sent.IsAwaitingApproval, sent.WasPublished));
        Assert.Equal(ContractorErrors.ConcurrentModification, (await PublishAsync(true)).Error);
        Assert.False((await PublishAsync(false)).Value.IsAwaitingApproval);
        Assert.True((await PublishAsync(true)).Value.IsAwaitingApproval);

        // It can be corrected while it waits.
        Assert.True((await update.ExecuteAsync(OwnerUserId, id, Stored().Version, ValidCommand() with { Name = "اسم جديد" })).Value.IsAwaitingApproval);

        // Once published, it comes and goes without them.
        Contractor approved = Stored();
        approved.Approve();
        await repo.TrySaveAsync(approved, approved.Version);
        Assert.False((await PublishAsync(false)).Value.IsPublished);
        Assert.True((await PublishAsync(true)).Value.IsPublished);
    }

    private static ToggleContractorPublishUseCase Toggle(
        IContractorRepository contractors,
        ReviewBeforePublicationMode mode = ReviewBeforePublicationMode.Off) =>
        new(contractors, new ContractorReviewPolicy(mode), TimeProvider.System);

    [Fact]
    public async Task Delete_fails_when_published()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateContractorUseCase(repo, clock);
        var toggleUseCase = Toggle(repo);
        var deleteUseCase = new DeleteContractorUseCase(repo, new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles()));

        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        await toggleUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, true);

        Result deleteResult = await deleteUseCase.ExecuteAsync(OwnerUserId, created.Value.Id);
        Assert.True(deleteResult.IsFailure);
    }

    [Fact]
    public async Task Delete_succeeds_when_unpublished()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateContractorUseCase(repo, clock);
        var deleteUseCase = new DeleteContractorUseCase(repo, new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles()));

        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        Result deleteResult = await deleteUseCase.ExecuteAsync(OwnerUserId, created.Value.Id);

        Assert.True(deleteResult.IsSuccess);
        Assert.Empty(repo.Items);
    }

    [Fact]
    public async Task Delete_fails_when_the_profile_changed_after_it_was_read()
    {
        var repo = new InMemoryContractorRepo();
        var createUseCase = new CreateContractorUseCase(repo, new FakeTimeProvider(DateTimeOffset.UtcNow));
        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());
        repo.ChangedByAnotherRequest = true;

        Result deleteResult = await new DeleteContractorUseCase(repo, new PhotoFileRemover(new InMemoryPhotoFileDeletions(), new NoPhotoFiles())).ExecuteAsync(OwnerUserId, created.Value.Id);

        Assert.Equal(ContractorErrors.ConcurrentModification, deleteResult.Error);
        Assert.Single(repo.Items);
    }

    [Fact]
    public async Task Public_profile_is_found_only_once_published()
    {
        var repo = new InMemoryContractorRepo();
        var create = new CreateContractorUseCase(repo, new FakeTimeProvider(DateTimeOffset.UtcNow));
        var getPublic = new GetPublicContractorUseCase(repo, new NoProjectPhotos());
        Contractor contractor = (await create.ExecuteAsync(OwnerUserId, ValidCommand())).Value;

        Assert.Equal(ContractorErrors.NotFound, (await getPublic.ExecuteAsync(contractor.Id)).Error);

        contractor.Publish();
        Result<PublicContractorItem> found = await getPublic.ExecuteAsync(contractor.Id);

        Assert.True(found.IsSuccess);
        Assert.Equal(contractor.Id, found.Value.Contractor.Id);
        Assert.Equal(ContractorErrors.NotFound, (await getPublic.ExecuteAsync(Guid.NewGuid())).Error);
        Assert.Equal(ContractorErrors.NotFound, (await getPublic.ExecuteAsync(Guid.Empty)).Error);
    }

    [Fact]
    public void Domain_validates_name_length()
    {
        Assert.Throws<ArgumentException>(() =>
            Contractor.Create(
                Guid.NewGuid(), OwnerUserId, "x", null, "Damascus", null,
                ContractorSpecialty.GeneralConstruction, "+963912345678", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Domain_validates_specialty()
    {
        Assert.Throws<ArgumentException>(() =>
            Contractor.Create(
                Guid.NewGuid(), OwnerUserId, "Valid Name", null, "Damascus", null,
                (ContractorSpecialty)999, "+963912345678", DateTimeOffset.UtcNow));
    }

    /// <summary>Every account signs in with the number of <see cref="ValidCommand"/>.</summary>
    internal sealed class InMemoryContractorRepo : IContractorRepository
    {
        public List<Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.Id == id));
        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.OwnerUserId == ownerUserId));
        public Task<bool> TryAddAsync(Contractor contractor, CancellationToken ct = default) { Items.Add(contractor); return Task.FromResult(true); }
        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken ct = default)
        {
            int idx = Items.FindIndex(c => c.Id == contractor.Id);
            if (idx >= 0)
            {
                Items[idx] = Contractor.Restore(
                    contractor.Id, contractor.OwnerUserId, expectedVersion + 1,
                    contractor.Name, contractor.Description, contractor.Governorate, contractor.District,
                    contractor.Specialty, contractor.Phone, contractor.IsPublished, contractor.CreatedAt,
                    contractor.SuspensionReason, contractor.ReviewRequestedAt,
                    contractor.RejectionReason, contractor.WasPublished);
            }
            return Task.FromResult(true);
        }
        /// <summary>When set, the profile behaves as if another request changed it after it was read.</summary>
        public bool ChangedByAnotherRequest { get; set; }

        public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>?>(!ChangedByAnotherRequest && Items.RemoveAll(c => c.Id == id && c.Version == expectedVersion) > 0 ? [] : null);
    }
}
