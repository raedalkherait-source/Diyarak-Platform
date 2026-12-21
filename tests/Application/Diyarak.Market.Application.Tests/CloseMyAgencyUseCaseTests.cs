using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class CloseMyAgencyUseCaseTests
{
    private static readonly Guid Owner = Guid.Parse("aaaaaaaa-1111-2222-3333-444444444444");

    [Fact]
    public async Task Owner_closes_own_agency_at_the_expected_version()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب الشام", null, "Damascus", "دمشق");
        var closure = new ClosureStore(succeeds: true);

        Result result = await Create(agency, closure).ExecuteAsync(Owner, agency.Version);

        Assert.True(result.IsSuccess);
        Assert.Equal([(agency.Id, agency.Version)], closure.Calls);
    }

    [Fact]
    public async Task User_without_an_agency_gets_not_found()
    {
        var closure = new ClosureStore(succeeds: true);

        Result result = await Create(null, closure).ExecuteAsync(Owner, 1);

        Assert.Equal(AgencyErrors.NotFound, result.Error);
        Assert.Empty(closure.Calls);
    }

    [Fact]
    public async Task Stale_version_is_refused_without_closing()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب الشام", null, "Damascus", "دمشق");
        var closure = new ClosureStore(succeeds: true);

        Result result = await Create(agency, closure).ExecuteAsync(Owner, agency.Version + 1);

        Assert.Equal(AgencyErrors.ConcurrentModification, result.Error);
        Assert.Empty(closure.Calls);
    }

    [Fact]
    public async Task Concurrent_change_during_closure_is_reported()
    {
        Agency agency = Agency.Create(Guid.NewGuid(), Owner, "مكتب الشام", null, "Damascus", "دمشق");

        Result result = await Create(agency, new ClosureStore(succeeds: false)).ExecuteAsync(Owner, agency.Version);

        Assert.Equal(AgencyErrors.ConcurrentModification, result.Error);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, -1)]
    public async Task Invalid_input_is_rejected(bool validUser, long version)
    {
        var closure = new ClosureStore(succeeds: true);

        Result result = await Create(null, closure).ExecuteAsync(validUser ? Owner : Guid.Empty, version);

        Assert.Equal(AgencyErrors.InvalidRequest, result.Error);
        Assert.Empty(closure.Calls);
    }

    private static CloseMyAgencyUseCase Create(Agency? agency, ClosureStore closure) =>
        new(new SingleAgencyRepository(agency), closure);

    private sealed class ClosureStore(bool succeeds) : IAgencyClosureStore
    {
        public List<(Guid AgencyId, long Version)> Calls { get; } = [];

        public Task<bool> TryCloseAsync(Guid agencyId, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Calls.Add((agencyId, expectedVersion));
            return Task.FromResult(succeeds);
        }
    }

    private sealed class SingleAgencyRepository(Agency? agency) : IAgencyRepository
    {
        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(agency?.Id == agencyId ? agency : null);

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(agency?.OwnerUserId == ownerUserId ? agency : null);

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
