using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class AgencyTests
{
    private static readonly Guid Owner = Guid.NewGuid();

    private static readonly Guid Moderator = Guid.NewGuid();

    [Fact]
    public async Task A_new_name_waits_for_moderators_and_other_details_do_not()
    {
        var repository = new Repository();
        Guid owner = Guid.NewGuid();
        var save = new SaveMyAgencyUseCase(
            repository, repository, new StubMarketTransactionRunner(), new AgencyReviewPolicy(ReviewBeforePublicationMode.NewPublishers), TimeProvider.System);
        Task<Result<Agency>> SaveAsync(string name, string city) =>
            save.ExecuteAsync(owner, new SaveAgencyCommand(name, null, null, city, repository.Items.SingleOrDefault()?.Version));

        Assert.False((await SaveAsync("مكتب الأمل", "حلب")).Value.IsPublic);
        DateTimeOffset? since = repository.Items.Single().ReviewRequestedAt;
        Assert.NotNull(since);

        // Another name keeps the place in the queue.
        Assert.Equal(since, (await SaveAsync("مكتب النور", "حلب")).Value.ReviewRequestedAt);

        Agency approved = repository.Items.Single();
        approved.Approve();
        await repository.TrySaveAsync(approved, approved.Version);
        Assert.True((await SaveAsync("مكتب النور", "حمص")).Value.IsPublic);
        Assert.False((await SaveAsync("مكتب الشام", "حمص")).Value.IsPublic);
    }

    [Fact]
    public void Verification_lifecycle_and_rename_resets_the_badge()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "  مكتب الشام العقاري ", "وصف", "Damascus", "دمشق");
        Assert.Equal("مكتب الشام العقاري", agency.Name);
        Assert.Equal(AgencyVerificationStatus.None, agency.VerificationStatus);

        Assert.Throws<InvalidOperationException>(() => agency.Verify(DateTimeOffset.UnixEpoch));
        agency.RequestVerification("SY-12345");
        Assert.Throws<InvalidOperationException>(() => agency.RequestVerification("again"));
        agency.Verify(DateTimeOffset.UnixEpoch);
        Assert.True(agency.IsVerified);

        agency.UpdateProfile("مكتب الشام العقاري", "وصف جديد", "Damascus", "دمشق");
        Assert.True(agency.IsVerified); // same name keeps the badge

        agency.UpdateProfile("مكتب آخر", null, "Damascus", "دمشق");
        Assert.Equal(AgencyVerificationStatus.None, agency.VerificationStatus);
        Assert.Null(agency.VerifiedAt);
    }

    [Fact]
    public void Rejection_needs_a_note_and_allows_a_new_request()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب حلب", null, null, "حلب");
        agency.RequestVerification("123");
        Assert.Throws<ArgumentException>(() => agency.Reject("  "));
        agency.Reject("الرقم غير صحيح");
        Assert.Equal(AgencyVerificationStatus.Rejected, agency.VerificationStatus);

        agency.RequestVerification("456");
        Assert.Equal(AgencyVerificationStatus.Pending, agency.VerificationStatus);
        Assert.Null(agency.VerificationNote);
    }

    [Theory]
    [InlineData("م", "دمشق")]
    [InlineData("مكتب\u0007", "دمشق")]
    [InlineData("مكتب", "")]
    public void Invalid_profiles_are_rejected(string name, string city)
    {
        Assert.Throws<ArgumentException>(() => Agency.Create(Guid.NewGuid(), Owner, name, null, null, city));
    }

    [Fact]
    public async Task Save_creates_then_updates_with_the_expected_version()
    {
        var repository = new Repository();
        var useCase = new SaveMyAgencyUseCase(repository, repository, new StubMarketTransactionRunner(), new AgencyReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System);

        Result<Agency> created = await useCase.ExecuteAsync(Owner, new SaveAgencyCommand("مكتب الريف", null, "RifDimashq", "جرمانا", null));
        Assert.True(created.IsSuccess);

        Result<Agency> stale = await useCase.ExecuteAsync(Owner, new SaveAgencyCommand("مكتب الريف", null, "RifDimashq", "جرمانا", 5));
        Assert.Equal(AgencyErrors.ConcurrentModification, stale.Error);

        Result<Agency> updated = await useCase.ExecuteAsync(Owner, new SaveAgencyCommand("مكتب الريف الجديد", null, "RifDimashq", "جرمانا", created.Value.Version));
        Assert.True(updated.IsSuccess);
        Assert.Equal("مكتب الريف الجديد", repository.Items.Single().Name);
    }

    [Theory]
    [InlineData("مكتب الأمل العقاري", "الامل للعقارات", true)]
    [InlineData("مكتب الأمل", "شركة الأمَـل - العقارية", true)]
    [InlineData("بيت الشام", "بيتالشام", true)]
    [InlineData("Aleppo Homes", "ALEPPO homes Agency", true)]
    [InlineData("مكتب الأمل", "مكتب الأمل حلب", false)]
    [InlineData("مكتب العقارات", "شركة العقارات", false)]
    [InlineData("مكتب ١٢", "مكتب 13", false)]
    public void Names_are_compared_the_way_visitors_read_them(string one, string other, bool same) =>
        Assert.Equal(same, AgencyName.Key(one) == AgencyName.Key(other));

    [Fact]
    public async Task The_name_of_a_verified_agency_is_refused_to_others()
    {
        var repository = new Repository();
        var save = new SaveMyAgencyUseCase(repository, repository, new StubMarketTransactionRunner(), new AgencyReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System);
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب الأمل العقاري", null, null, "حلب");
        repository.Items.Add(agency);
        SaveAgencyCommand Command(string name, string city, long? version) => new(name, null, null, city, version);

        // Before a moderator has checked it, the name is nobody's.
        var early = Guid.NewGuid();
        Result<Agency> first = await save.ExecuteAsync(early, Command("الامل للعقارات", "حمص", null));
        Assert.True(first.IsSuccess);
        IReadOnlyDictionary<Guid, IReadOnlyList<NamedAgency>> namesakes = await new FindAgencyNamesakesUseCase(repository).ExecuteAsync([agency]);
        Assert.Equal(first.Value.Id, Assert.Single(namesakes[agency.Id]).Id);

        agency.RequestVerification("1");
        agency.Verify(Now);
        Assert.Equal(AgencyErrors.NameTaken, (await save.ExecuteAsync(Owner, Command("شركة الأمل", "دمشق", null))).Error);
        Result<Agency> other = await save.ExecuteAsync(Owner, Command("مكتب الأمل دمشق", "دمشق", null));
        Assert.True(other.IsSuccess);
        Assert.Empty(await new FindAgencyNamesakesUseCase(repository).ExecuteAsync([other.Value]));
        Assert.Equal(AgencyErrors.NameTaken, (await save.ExecuteAsync(Owner, Command("مكتب الأمل", "دمشق", other.Value.Version))).Error);

        // Who had the name before can correct the rest, and the verified agency can write its name another way.
        Assert.True((await save.ExecuteAsync(early, Command("الأمل للعقارات", "حماة", first.Value.Version))).IsSuccess);
        Assert.True((await save.ExecuteAsync(agency.OwnerUserId, Command("الأمل", "حلب", agency.Version))).IsSuccess);
    }

    [Theory]
    [InlineData("Narnia")]
    [InlineData("3")]
    public async Task Unknown_governorates_are_rejected(string governorate)
    {
        Result<Agency> result = await new SaveMyAgencyUseCase(new Repository(), new Repository(), new StubMarketTransactionRunner(), new AgencyReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System)
            .ExecuteAsync(Owner, new SaveAgencyCommand("مكتب", null, governorate, "دمشق", null));

        Assert.Equal(AgencyErrors.InvalidRequest, result.Error);
    }

    [Fact]
    public async Task Moderators_verify_and_reject_only_pending_agencies()
    {
        var repository = new Repository();
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب حمص", null, "Homs", "حمص");
        repository.Items.Add(agency);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();
        var decide = new DecideAgencyVerificationUseCase(repository, new StubMarketTransactionRunner(), log, notices, new FakeTimeProvider(Now));

        Assert.Equal(AgencyErrors.InvalidTransition, (await decide.ExecuteAsync(agency.Id, Moderator, AgencyVerificationDecision.Verify, null)).Error);

        Result<Agency> requested = await new RequestAgencyVerificationUseCase(repository).ExecuteAsync(Owner, "HMS-1", agency.Version);
        Assert.True(requested.IsSuccess);

        Result<Agency> verified = await decide.ExecuteAsync(agency.Id, Moderator, AgencyVerificationDecision.Verify, null);
        Assert.True(verified.IsSuccess);
        Assert.Equal(Now, verified.Value.VerifiedAt);

        // Only the successful decision is logged, attributed to the moderator.
        ModerationLogEntry entry = Assert.Single(log.Entries);
        Assert.Equal((ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, agency.Id, Moderator), (entry.Action, entry.SubjectType, entry.SubjectId, entry.ModeratorUserId));
        Assert.Equal(AgencyErrors.InvalidRequest, (await decide.ExecuteAsync(agency.Id, Guid.Empty, AgencyVerificationDecision.Verify, null)).Error);

        // The owner is told, once, about the decision that succeeded (ADR-0096).
        Assert.Equal((agency.Id, OwnerNoticeKind.AgencyVerified, Now), notices.Items.Select(item => (item.SubjectId, item.Kind, item.RecordedAt)).Single());
    }

    [Fact]
    public async Task Rejecting_an_agency_records_a_notice_for_its_owner()
    {
        var repository = new Repository();
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب حماة", null, "Hama", "حماة");
        agency.RequestVerification("HM-7");
        repository.Items.Add(agency);
        var notices = new InMemoryOwnerNoticeOutbox();
        var decide = new DecideAgencyVerificationUseCase(repository, new StubMarketTransactionRunner(), new RecordingModerationLog(), notices, new FakeTimeProvider(Now));

        Assert.True((await decide.ExecuteAsync(agency.Id, Moderator, AgencyVerificationDecision.Reject, "السجل غير مقروء")).IsSuccess);

        Assert.Equal((agency.Id, OwnerNoticeKind.AgencyRejected), notices.Waiting.Select(item => (item.SubjectId, item.Kind)).Single());
    }

    private static readonly DateTimeOffset Now = new(2026, 11, 21, 12, 0, 0, TimeSpan.Zero);

    private sealed class Repository : IAgencyRepository, IAgencyNameQuery
    {
        public List<Agency> Items { get; } = [];

        public Task<IReadOnlyList<NamedAgency>> ListAsync(bool verifiedOnly, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NamedAgency>>([.. Items
                .Where(item => !verifiedOnly || item.IsVerified)
                .Select(item => new NamedAgency(item.Id, item.Name, item.City, item.VerificationStatus, item.IsSuspended))]);

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Id == agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.OwnerUserId == ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(Items.Where(item => ownerUserIds.Contains(item.OwnerUserId)).ToDictionary(item => item.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(Items.Where(item => agencyIds.Contains(item.Id)).ToDictionary(item => item.Id));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. Items.Where(item => item.VerificationStatus == status)]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            Items.Add(agency);
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default)
        {
            int index = Items.FindIndex(item => item.Id == agency.Id);
            Items[index] = Agency.Restore(
                agency.Id, agency.OwnerUserId, expectedVersion + 1, agency.Name, agency.Description, agency.Governorate, agency.City,
                agency.VerificationStatus, agency.RegistrationNumber, agency.VerificationNote, agency.VerifiedAt,
                agency.SuspensionReason, agency.ReviewRequestedAt);
            return Task.FromResult(true);
        }
    }
}
