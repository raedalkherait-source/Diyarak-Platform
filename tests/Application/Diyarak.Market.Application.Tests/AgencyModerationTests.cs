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
    [InlineData("+963944000010", null, "+963944000010")]
    [InlineData("  +963944000010 ", null, "+963944000010")]
    [InlineData("+12025550123", null, "+12025550123")]
    [InlineData("0944000010", "0944000010", null)]
    [InlineData("+963 944 000 010", "+963 944 000 010", null)]
    [InlineData("+0963944000010", "+0963944000010", null)]
    [InlineData("+1234567", "+1234567", null)]
    [InlineData("+12345678901234567", "+12345678901234567", null)]
    [InlineData("  مكتب الشام ", "مكتب الشام", null)]
    [InlineData("   ", null, null)]
    [InlineData(null, null, null)]
    public async Task Search_treats_only_E164_text_as_an_owner_phone(string? search, string? expectedName, string? expectedPhone)
    {
        var query = new RecordingQuery();
        var useCase = new SearchAgenciesForModerationUseCase(query, new FakeTimeProvider(Now));

        Result<AgencyForModerationPage> result = await useCase.ExecuteAsync(search, 3);

        Assert.True(result.IsSuccess);
        Assert.Equal((expectedName, expectedPhone, 100, 50, Now), Assert.Single(query.Searches));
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
        query.Items.Add(new AgencyForModeration(agency, "+963944000010", null));
        var useCase = new GetAgencyForModerationUseCase(query, new FakeTimeProvider(Now));

        Assert.Equal("+963944000010", (await useCase.ExecuteAsync(agency.Id)).Value.OwnerPhoneNumber);
        Assert.Equal(AgencyModerationErrors.NotFound, (await useCase.ExecuteAsync(Guid.NewGuid())).Error);
        Assert.Equal(AgencyModerationErrors.NotFound, (await useCase.ExecuteAsync(Guid.Empty)).Error);
    }

    private sealed class RecordingQuery : IAgencyModerationQuery
    {
        public List<AgencyForModeration> Items { get; } = [];

        public List<(string? Name, string? Phone, int Skip, int Take, DateTimeOffset Now)> Searches { get; } = [];

        public Task<AgencyForModerationPage> SearchAsync(string? nameContains, string? ownerPhoneNumber, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken = default)
        {
            Searches.Add((nameContains, ownerPhoneNumber, skip, take, now));
            return Task.FromResult(new AgencyForModerationPage([], false));
        }

        public Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Agency.Id == agencyId));
    }
}
