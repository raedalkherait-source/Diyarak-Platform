using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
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
            (await new UpdateContractorUseCase(repo, new AccountPhones(), new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System).ExecuteAsync(OwnerUserId, created.Id, created.Version, ValidCommand() with { Governorate = governorate })).Error);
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
        var updateUseCase = new UpdateContractorUseCase(repo, new AccountPhones(), new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);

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
        var toggleUseCase = Toggle(repo, new AccountPhones());

        Result<Contractor> created = await createUseCase.ExecuteAsync(OwnerUserId, ValidCommand());

        Result<Contractor> published = await toggleUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 1, true);
        Assert.True(published.IsSuccess);
        Assert.True(repo.Items.Single().IsPublished);

        Result<Contractor> unpublished = await toggleUseCase.ExecuteAsync(OwnerUserId, created.Value.Id, 2, false);
        Assert.True(unpublished.IsSuccess);
        Assert.False(repo.Items.Single().IsPublished);
    }

    [Fact]
    public async Task Only_a_confirmed_number_is_published()
    {
        var repo = new InMemoryContractorRepo();
        var phones = new AccountPhones();
        var codes = new PhoneCodes();
        var update = new UpdateContractorUseCase(repo, phones, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);
        var toggle = Toggle(repo, phones);
        var send = new SendContractorPhoneCodeUseCase(repo, phones, codes);
        var confirm = new ConfirmContractorPhoneUseCase(repo, phones, codes);
        SaveContractorCommand other = ValidCommand() with { Phone = "+963944555666" };
        Contractor profile = (await new CreateContractorUseCase(repo, TimeProvider.System).ExecuteAsync(OwnerUserId, ValidCommand())).Value;
        Guid id = profile.Id;

        // The number of the account needs no code, and none is paid for.
        Assert.Equal(ContractorErrors.PhoneAlreadyConfirmed, (await send.ExecuteAsync(OwnerUserId, id)).Error);
        Assert.True((await toggle.ExecuteAsync(OwnerUserId, id, profile.Version, true)).IsSuccess);

        // Another number takes the profile down until it is confirmed.
        Assert.False((await update.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, other)).Value.IsPublished);
        Assert.Equal(ContractorErrors.PhoneNotConfirmed, (await toggle.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, true)).Error);
        Assert.Equal(ContractorErrors.NotFound, (await send.ExecuteAsync(Guid.NewGuid(), id)).Error);
        Assert.Equal(ContractorErrors.NotFound, (await confirm.ExecuteAsync(Guid.NewGuid(), id, PhoneCodes.Code)).Error);
        Assert.True((await send.ExecuteAsync(OwnerUserId, id)).IsSuccess);
        Assert.Equal(other.Phone, Assert.Single(codes.SentTo));
        Assert.Equal(PhoneCodes.Wrong, (await confirm.ExecuteAsync(OwnerUserId, id, "000000")).Error);
        Assert.False(repo.Items.Single().PhoneConfirmedByCode);
        Assert.True((await confirm.ExecuteAsync(OwnerUserId, id, PhoneCodes.Code)).IsSuccess);
        Assert.True((await toggle.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, true)).IsSuccess);

        // It holds while the number stays, and only for that number.
        Assert.True((await update.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, other with { Name = "اسم جديد" })).Value.IsPublished);
        Assert.False((await update.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, other with { Phone = "+963944777888" })).Value.IsPublished);
        Assert.False((await update.ExecuteAsync(OwnerUserId, id, repo.Items.Single().Version, other)).Value.PhoneConfirmedByCode);
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.NewPublishers)]
    [InlineData(ReviewBeforePublicationMode.All)]
    public async Task Only_the_first_publication_waits_for_moderators(ReviewBeforePublicationMode mode)
    {
        var repo = new InMemoryContractorRepo();
        var phones = new AccountPhones();
        var toggle = Toggle(repo, phones, mode);
        var update = new UpdateContractorUseCase(repo, phones, new ContractorReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);
        Guid id = (await new CreateContractorUseCase(repo, TimeProvider.System).ExecuteAsync(OwnerUserId, ValidCommand())).Value.Id;
        Contractor Stored() => repo.Items.Single();
        Task<Result<Contractor>> PublishAsync(bool publish) => toggle.ExecuteAsync(OwnerUserId, id, Stored().Version, publish);

        // Sent, taken back, and sent again.
        Contractor sent = (await PublishAsync(true)).Value;
        Assert.Equal((false, true, false), (sent.IsPublished, sent.IsAwaitingApproval, sent.WasPublished));
        Assert.Equal(ContractorErrors.ConcurrentModification, (await PublishAsync(true)).Error);
        Assert.False((await PublishAsync(false)).Value.IsAwaitingApproval);
        Assert.True((await PublishAsync(true)).Value.IsAwaitingApproval);

        // It can be corrected while it waits, but not to a number that nobody confirmed.
        Assert.True((await update.ExecuteAsync(OwnerUserId, id, Stored().Version, ValidCommand() with { Name = "اسم جديد" })).Value.IsAwaitingApproval);
        Contractor changed = (await update.ExecuteAsync(OwnerUserId, id, Stored().Version, ValidCommand() with { Phone = "+963944555666" })).Value;
        Assert.Equal((false, false), (changed.IsPublished, changed.IsAwaitingApproval));
        Assert.Equal(ContractorErrors.PhoneNotConfirmed, (await PublishAsync(true)).Error);

        // Once published, it comes and goes without them.
        Contractor confirmed = Stored();
        confirmed.ConfirmPhone();
        Assert.True((await PublishAsync(true)).Value.IsAwaitingApproval);
        Contractor approved = Stored();
        approved.Approve();
        await repo.TrySaveAsync(approved, approved.Version);
        Assert.False((await PublishAsync(false)).Value.IsPublished);
        Assert.True((await PublishAsync(true)).Value.IsPublished);
    }

    private static ToggleContractorPublishUseCase Toggle(
        IContractorRepository contractors,
        IPublisherPhoneLookup phones,
        ReviewBeforePublicationMode mode = ReviewBeforePublicationMode.Off) =>
        new(contractors, phones, new ContractorReviewPolicy(mode), TimeProvider.System);

    [Fact]
    public async Task Delete_fails_when_published()
    {
        var repo = new InMemoryContractorRepo();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var createUseCase = new CreateContractorUseCase(repo, clock);
        var toggleUseCase = Toggle(repo, new AccountPhones());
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
    private sealed class AccountPhones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(PhoneNumber.Create(ValidCommand().Phone));
    }

    private sealed class PhoneCodes : IPhoneCodes
    {
        public const string Code = "123456";

        public static readonly Error Wrong = Error.Validation("test.wrong_code", "Wrong code.");

        public List<string> SentTo { get; } = [];

        public Task<Result> SendAsync(string phone, CancellationToken cancellationToken = default)
        {
            SentTo.Add(phone);
            return Task.FromResult(Result.Success());
        }

        public Task<Result> ConfirmAsync(string phone, string? code, CancellationToken cancellationToken = default) =>
            Task.FromResult(code == Code && SentTo.Contains(phone) ? Result.Success() : Result.Failure(Wrong));
    }

    internal sealed class InMemoryContractorRepo : IContractorRepository
    {
        public List<Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.Id == id));
        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken ct = default) =>
            Task.FromResult(Items.Find(c => c.OwnerUserId == ownerUserId));
        public Task<IReadOnlyList<Contractor>> ListPublishedAsync(int offset, int take, string? governorate, ContractorSpecialty? specialty, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Contractor>>([.. Items
                .Where(c => c.IsPublished && (governorate == null || c.Governorate == governorate) && (!specialty.HasValue || c.Specialty == specialty.Value))
                .Skip(offset).Take(take)]);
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
                    contractor.SuspensionReason, contractor.ReviewRequestedAt, contractor.PhoneConfirmedByCode,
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
