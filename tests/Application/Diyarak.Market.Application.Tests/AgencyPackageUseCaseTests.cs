using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class AgencyPackageUseCaseTests
{
    private static readonly Guid Moderator = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private static readonly DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Package_creation_validates_inputs()
    {
        Assert.Throws<ArgumentException>(() => AgencyPackage.Create(Guid.NewGuid(), Guid.Empty, 10, Now.AddDays(30), null, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 0, Now.AddDays(30), null, Now));
        Assert.Throws<ArgumentException>(() => AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddSeconds(-1), null, Now));
    }

    [Fact]
    public void Package_is_active_before_expiry_and_inactive_after()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 20, Now.AddDays(30), "test", Now);

        Assert.True(package.IsActive(Now));
        Assert.True(package.IsActive(Now.AddDays(29)));
        Assert.False(package.IsActive(Now.AddDays(31)));
    }

    [Fact]
    public void Revoking_a_package_makes_it_inactive()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 20, Now.AddDays(30), null, Now);
        Assert.True(package.IsActive(Now));

        package.Revoke(Now.AddDays(1));
        Assert.False(package.IsActive(Now));
        Assert.True(package.IsRevoked);
        Assert.NotNull(package.RevokedAt);
    }

    [Fact]
    public void Revoking_twice_throws()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 20, Now.AddDays(30), null, Now);
        package.Revoke(Now);
        Assert.Throws<InvalidOperationException>(() => package.Revoke(Now));
    }

    [Fact]
    public void Note_length_is_validated()
    {
        string longNote = new('x', AgencyPackage.MaximumNoteLength + 1);
        Assert.Throws<ArgumentException>(() => AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddDays(30), longNote, Now));
    }

    [Fact]
    public async Task Assigning_a_package_again_adds_logs_and_announces_it_once()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Test Agency", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();
        var useCase = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, new FakeTimeProvider(Now));
        var packageId = Guid.NewGuid();

        Result<AgencyPackage> first = await useCase.ExecuteAsync(agency.Id, Moderator, 50, 90, null, packageId);
        Result<AgencyPackage> second = await useCase.ExecuteAsync(agency.Id, Moderator, 50, 90, null, packageId);

        Assert.Equal(packageId, first.Value.Id);
        Assert.Equal(AgencyPackageErrors.IdentifierTaken, second.Error);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(agency.Id, Moderator, 50, 90, null, Guid.Empty)).Error);
        Assert.Single(await packages.ListByAgencyAsync(agency.Id));
        Assert.Single(log.Entries);
        Assert.Single(notices.Items);
    }

    [Fact]
    public async Task Assign_package_to_existing_agency()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Test Agency", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        var useCase = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock);
        Result<AgencyPackage> result = await useCase.ExecuteAsync(agency.Id, Moderator, 50, 90, "Premium package");

        Assert.True(result.IsSuccess);
        Assert.Equal(50, result.Value.ListingQuota);
        Assert.Equal(Now.AddDays(90), result.Value.ExpiresAt);
        Assert.Equal("Premium package", result.Value.Note);
        ModerationLogEntry entry = Assert.Single(log.Entries);
        Assert.Equal((ModerationLogAction.AgencyPackageAssigned, ModerationLogSubject.Agency, agency.Id, Moderator, Now), (entry.Action, entry.SubjectType, entry.SubjectId, entry.ModeratorUserId, entry.OccurredAt));
        Assert.Equal("Premium package", entry.Note);
        Assert.Equal($"packageId={result.Value.Id}; listingQuota=50; durationDays=90", entry.Details);
        Assert.Equal((result.Value.Id, OwnerNoticeKind.AgencyPackageAssigned, Now), notices.Waiting.Select(item => (item.SubjectId, item.Kind, item.RecordedAt)).Single());
    }

    [Fact]
    public async Task Assign_rejects_nonexistent_agency()
    {
        var agencies = new InMemoryAgencyRepository();
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        var useCase = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock);
        Result<AgencyPackage> result = await useCase.ExecuteAsync(Guid.NewGuid(), Moderator, 50, 90, null);

        Assert.False(result.IsSuccess);
        Assert.Equal(AgencyPackageErrors.AgencyNotFound, result.Error);
        Assert.Empty(log.Entries);
        Assert.Empty(notices.Items);
    }

    [Fact]
    public async Task Assign_rejects_bad_inputs()
    {
        var agencies = new InMemoryAgencyRepository();
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        var useCase = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.Empty, Moderator, 50, 90, null)).Error);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.NewGuid(), Moderator, 0, 90, null)).Error);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.NewGuid(), Moderator, 50, 0, null)).Error);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.NewGuid(), Moderator, 50, 366, null)).Error);
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.NewGuid(), Guid.Empty, 50, 90, null)).Error);
    }

    [Fact]
    public async Task Revoke_package()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Test", null, null, "حلب");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        var assignUseCase = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock);
        Result<AgencyPackage> assigned = await assignUseCase.ExecuteAsync(agency.Id, Moderator, 50, 90, null);

        var revokeUseCase = new RevokeAgencyPackageUseCase(packages, new StubMarketTransactionRunner(), log, notices, clock);
        Result result = await revokeUseCase.ExecuteAsync(agency.Id, assigned.Value.Id, Moderator);
        Assert.True(result.IsSuccess);

        AgencyPackage? revoked = await packages.FindByIdAsync(assigned.Value.Id);
        Assert.NotNull(revoked);
        Assert.True(revoked.IsRevoked);
        Assert.Equal([ModerationLogAction.AgencyPackageAssigned, ModerationLogAction.AgencyPackageRevoked], log.Entries.Select(entry => entry.Action));
        Assert.Equal($"packageId={assigned.Value.Id}", log.Entries[1].Details);

        // Revoked before the owner heard of it: nothing is left to tell (ADR-0096).
        Assert.Empty(notices.Items);
    }

    [Fact]
    public async Task Revoking_a_package_the_owner_was_told_about_records_a_notice_and_an_expired_one_does_not()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Test", null, null, "حلب");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();
        var assign = new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock);
        var revoke = new RevokeAgencyPackageUseCase(packages, new StubMarketTransactionRunner(), log, notices, clock);

        AgencyPackage active = (await assign.ExecuteAsync(agency.Id, Moderator, 50, 90, null)).Value;
        AgencyPackage expiring = (await assign.ExecuteAsync(agency.Id, Moderator, 20, 1, null)).Value;
        foreach (InMemoryOwnerNoticeOutbox.Item item in notices.Waiting.ToList())
            await notices.TryCompleteAsync(new OwnerNotice(item.Id, item.SubjectId, item.Kind, item.RecordedAt), OwnerNoticeOutcome.Sent, Now);
        clock.Advance(TimeSpan.FromDays(2));

        Assert.True((await revoke.ExecuteAsync(agency.Id, active.Id, Moderator)).IsSuccess);
        Assert.True((await revoke.ExecuteAsync(agency.Id, expiring.Id, Moderator)).IsSuccess);

        Assert.Equal((active.Id, OwnerNoticeKind.AgencyPackageRevoked), notices.Waiting.Select(item => (item.SubjectId, item.Kind)).Single());
    }

    [Fact]
    public async Task Revoke_nonexistent_fails()
    {
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        var useCase = new RevokeAgencyPackageUseCase(packages, new StubMarketTransactionRunner(), log, notices, clock);
        Assert.Equal(AgencyPackageErrors.PackageNotFound, (await useCase.ExecuteAsync(Guid.NewGuid(), Guid.NewGuid(), Moderator)).Error);
    }

    [Fact]
    public async Task Revoke_package_of_another_agency_fails_and_keeps_it_active()
    {
        Agency owner = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Owner", null, null, "حلب");
        Agency other = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Other", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(owner);
        await agencies.TryAddAsync(other);
        var packages = new InMemoryPackageRepository();
        var clock = new FakeTimeProvider(Now);
        var log = new RecordingModerationLog();
        var notices = new InMemoryOwnerNoticeOutbox();

        Result<AgencyPackage> assigned = await new AssignAgencyPackageUseCase(agencies, packages, new StubMarketTransactionRunner(), log, notices, clock).ExecuteAsync(owner.Id, Moderator, 50, 90, null);

        Result result = await new RevokeAgencyPackageUseCase(packages, new StubMarketTransactionRunner(), log, notices, clock).ExecuteAsync(other.Id, assigned.Value.Id, Moderator);

        Assert.Equal(AgencyPackageErrors.PackageNotFound, result.Error);
        AgencyPackage? stored = await packages.FindByIdAsync(assigned.Value.Id);
        Assert.NotNull(stored);
        Assert.False(stored.IsRevoked);
        Assert.Equal([ModerationLogAction.AgencyPackageAssigned], log.Entries.Select(entry => entry.Action));
    }

    [Fact]
    public async Task Revoke_with_empty_agency_is_invalid()
    {
        var useCase = new RevokeAgencyPackageUseCase(new InMemoryPackageRepository(), new StubMarketTransactionRunner(), new RecordingModerationLog(), new InMemoryOwnerNoticeOutbox(), new FakeTimeProvider(Now));
        Assert.Equal(AgencyPackageErrors.InvalidRequest, (await useCase.ExecuteAsync(Guid.Empty, Guid.NewGuid(), Moderator)).Error);
    }

    [Fact]
    public async Task Quota_uses_free_default_without_agency()
    {
        var agencies = new InMemoryAgencyRepository();
        var packages = new InMemoryPackageRepository();
        var counter = new FakeCounter(3);
        var clock = new FakeTimeProvider(Now);

        var useCase = new GetListingQuotaUseCase(agencies, packages, counter, clock);
        ListingQuotaInfo info = await useCase.ExecuteAsync(Guid.NewGuid());

        Assert.Equal(AgencyPackage.DefaultFreeQuota, info.Quota);
        Assert.Equal(3, info.ActiveListings);
        Assert.True(info.CanPublish);
        Assert.Null(info.ActivePackage);
    }

    [Fact]
    public async Task Quota_uses_active_package_when_present()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "Test", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), agency.Id, 100, Now.AddDays(30), null, Now);
        await packages.TryAddAsync(package);
        var counter = new FakeCounter(50);
        var clock = new FakeTimeProvider(Now);

        var useCase = new GetListingQuotaUseCase(agencies, packages, counter, clock);
        ListingQuotaInfo info = await useCase.ExecuteAsync(agency.OwnerUserId);

        Assert.Equal(100, info.Quota);
        Assert.Equal(50, info.ActiveListings);
        Assert.Equal(50, info.Remaining);
        Assert.True(info.CanPublish);
        Assert.NotNull(info.ActivePackage);
    }

    [Fact]
    public async Task Publish_blocked_when_quota_exceeded()
    {
        Guid userId = Guid.NewGuid();
        var listings = new InMemoryListingRepository();
        var propertyChecker = new FakePropertyChecker(true);
        var agencies = new InMemoryAgencyRepository();
        var packages = new InMemoryPackageRepository();
        var counter = new FakeCounter(AgencyPackage.DefaultFreeQuota);
        var clock = new FakeTimeProvider(Now);
        var txRunner = new FakeTransactionRunner();

        MarketListing listing = Create(userId, publish: false);
        await listings.AddAsync(listing);

        var useCase = new PublishListingUseCase(
            listings, propertyChecker, txRunner, counter, agencies, packages, clock);

        Result result = await useCase.ExecuteAsync(listing.Id, userId);
        Assert.False(result.IsSuccess);
        Assert.Equal(PublishListingErrors.QuotaExceeded, result.Error);
    }

    [Fact]
    public async Task Publish_allowed_when_under_quota()
    {
        Guid userId = Guid.NewGuid();
        var listings = new InMemoryListingRepository();
        var propertyChecker = new FakePropertyChecker(true);
        var agencies = new InMemoryAgencyRepository();
        var packages = new InMemoryPackageRepository();
        var counter = new FakeCounter(AgencyPackage.DefaultFreeQuota - 1);
        var clock = new FakeTimeProvider(Now);
        var txRunner = new FakeTransactionRunner();

        MarketListing listing = Create(userId, publish: false);
        await listings.AddAsync(listing);

        var useCase = new PublishListingUseCase(
            listings, propertyChecker, txRunner, counter, agencies, packages, clock);

        Result result = await useCase.ExecuteAsync(listing.Id, userId);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Publish_allowed_with_active_package_raising_quota()
    {
        Guid userId = Guid.NewGuid();
        Agency agency = Agency.Create(Guid.NewGuid(), userId, "My Agency", null, null, "دمشق");
        var agencies = new InMemoryAgencyRepository();
        await agencies.TryAddAsync(agency);
        var packages = new InMemoryPackageRepository();
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), agency.Id, 100, Now.AddDays(30), null, Now);
        await packages.TryAddAsync(package);
        var counter = new FakeCounter(50);
        var clock = new FakeTimeProvider(Now);
        var txRunner = new FakeTransactionRunner();
        var listings = new InMemoryListingRepository();
        var propertyChecker = new FakePropertyChecker(true);

        MarketListing listing = Create(userId, publish: false);
        await listings.AddAsync(listing);

        var useCase = new PublishListingUseCase(
            listings, propertyChecker, txRunner, counter, agencies, packages, clock);

        Result result = await useCase.ExecuteAsync(listing.Id, userId);
        Assert.True(result.IsSuccess);
    }

    private static MarketListing Create(Guid userId, bool publish)
    {
        var subjectReference = new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property);
        var listing = new MarketListing(Guid.NewGuid(), userId, subjectReference);
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Test listing"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.SetContact(new ListingContactOptions(true, true));

        if (publish)
            listing.Publish(Now);

        return listing;
    }

    private sealed class InMemoryAgencyRepository : IAgencyRepository
    {
        private readonly List<Agency> _agencies = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_agencies.Find(a => a.Id == agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_agencies.Find(a => a.OwnerUserId == ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                _agencies.Where(a => ownerUserIds.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                _agencies.Where(a => agencyIds.Contains(a.Id)).ToDictionary(a => a.Id));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. _agencies.Where(a => a.VerificationStatus == status).Take(take)]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            if (_agencies.Exists(a => a.OwnerUserId == agency.OwnerUserId))
                return Task.FromResult(false);
            _agencies.Add(agency);
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryPackageRepository : IAgencyPackageRepository
    {
        private readonly List<AgencyPackage> _packages = [];

        public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_packages.Find(p => p.Id == packageId));

        public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(_packages.Find(p => p.AgencyId == agencyId && p.IsActive(now)));

        public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgencyPackage>>([.. _packages.Where(p => p.AgencyId == agencyId)]);

        public Task<bool> TryAddAsync(AgencyPackage package, CancellationToken cancellationToken = default)
        {
            if (_packages.Exists(p => p.Id == package.Id)) return Task.FromResult(false);
            _packages.Add(package);
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default)
        {
            int index = _packages.FindIndex(p => p.Id == package.Id);
            if (index >= 0) _packages[index] = package;
            return Task.FromResult(index >= 0);
        }
    }

    private sealed class InMemoryListingRepository : IMarketListingRepository
    {
        private readonly List<MarketListing> _listings = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_listings.Find(l => l.Id == listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. _listings.Where(l => l.PublisherUserId == publisherUserId)]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default)
        {
            _listings.Add(listing);
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FakePropertyChecker(bool exists) : IPropertyExistenceChecker
    {
        public Task<bool> ExistsAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(exists);
    }

    private sealed class FakeCounter(int count) : IActiveListingCounter
    {
        public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(count);

        public Task<int> HoldAndCountActiveAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(count);
    }


    private sealed class FakeTransactionRunner : IMarketTransactionRunner
    {
        public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
    }
}
