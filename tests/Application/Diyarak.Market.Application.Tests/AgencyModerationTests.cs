using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class AgencyModerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Owner@Example.test", null, "owner@example.test")]
    [InlineData(" owner@example.test ", null, "owner@example.test")]
    [InlineData("owner@example", "owner@example", null)]
    [InlineData("  مكتب الشام ", "مكتب الشام", null)]
    [InlineData("   ", null, null)]
    [InlineData(null, null, null)]
    public async Task Search_treats_only_an_address_as_an_owner(string? search, string? expectedName, string? expectedEmail)
    {
        var query = new RecordingQuery();
        var useCase = new SearchAgenciesForModerationUseCase(query, new FakeTimeProvider(Now));

        Result<AgencyForModerationPage> result = await useCase.ExecuteAsync(search, 3);

        Assert.True(result.IsSuccess);
        Assert.Equal((expectedName, expectedEmail, 100, 50, Now), Assert.Single(query.Searches));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(201)]
    public async Task Search_rejects_pages_outside_the_range(int page)
    {
        var query = new RecordingQuery();
        var useCase = new SearchAgenciesForModerationUseCase(query, new FakeTimeProvider(Now));

        Assert.Equal(AgencyModerationErrors.InvalidRequest, (await useCase.ExecuteAsync(null, page)).Error);
        Assert.Empty(query.Searches);
    }

    [Fact]
    public async Task Search_rejects_text_longer_than_the_limit_after_trimming()
    {
        var query = new RecordingQuery();
        var useCase = new SearchAgenciesForModerationUseCase(query, new FakeTimeProvider(Now));

        Assert.True((await useCase.ExecuteAsync($"  {new string('x', 100)}  ", 1)).IsSuccess);
        Assert.Equal(AgencyModerationErrors.InvalidRequest, (await useCase.ExecuteAsync(new string('x', 101), 1)).Error);
    }

    [Fact]
    public async Task Get_returns_not_found_for_missing_or_empty_ids()
    {
        var query = new RecordingQuery();
        Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب الشام", null, null, "دمشق");
        query.Items.Add(new AgencyForModeration(agency, "u963944000010@example.test", null));
        var useCase = new GetAgencyForModerationUseCase(query, new FakeTimeProvider(Now));

        Assert.Equal("u963944000010@example.test", (await useCase.ExecuteAsync(agency.Id)).Value.OwnerEmail);
        Assert.Equal(AgencyModerationErrors.NotFound, (await useCase.ExecuteAsync(Guid.NewGuid())).Error);
        Assert.Equal(AgencyModerationErrors.NotFound, (await useCase.ExecuteAsync(Guid.Empty)).Error);
    }

    private sealed class RecordingQuery : IAgencyModerationQuery
    {
        public List<AgencyForModeration> Items { get; } = [];

        public List<(string? Name, string? Email, int Skip, int Take, DateTimeOffset Now)> Searches { get; } = [];

        public Task<AgencyForModerationPage> SearchAsync(string? nameContains, string? ownerEmail, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken = default)
        {
            Searches.Add((nameContains, ownerEmail, skip, take, now));
            return Task.FromResult(new AgencyForModerationPage([], false));
        }

        public Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Agency.Id == agencyId));
    }
}
