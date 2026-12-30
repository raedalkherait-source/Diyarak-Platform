using Diyarak.Market.Application.Accounts;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExportAccountDataUseCaseTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Export_reads_the_signed_in_users_data_stamped_with_the_current_time()
    {
        var store = new ExportStore();

        Result<AccountDataExport> result = await new ExportAccountDataUseCase(store, new FakeTimeProvider(Now)).ExecuteAsync(UserId);

        Assert.True(result.IsSuccess);
        Assert.Equal([(UserId, Now)], store.Requests);
        Assert.Equal(UserId, result.Value.UserId);
        Assert.Equal(Now, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task Empty_user_is_rejected_without_reading_anything()
    {
        var store = new ExportStore();

        Result<AccountDataExport> result = await new ExportAccountDataUseCase(store, new FakeTimeProvider(Now)).ExecuteAsync(Guid.Empty);

        Assert.False(result.IsSuccess);
        Assert.Equal("market.account_export.invalid_request", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Empty(store.Requests);
    }

    [Fact]
    public void Constructor_rejects_missing_dependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ExportAccountDataUseCase(null!, TimeProvider.System));
        Assert.Throws<ArgumentNullException>(() => new ExportAccountDataUseCase(new ExportStore(), null!));
    }

    private sealed class ExportStore : IAccountDataExportStore
    {
        public List<(Guid UserId, DateTimeOffset GeneratedAt)> Requests { get; } = [];

        public Task<AccountDataExport> ExportAsync(Guid userId, DateTimeOffset generatedAt, CancellationToken cancellationToken = default)
        {
            Requests.Add((userId, generatedAt));
            return Task.FromResult(new AccountDataExport(generatedAt, userId, [], null, [], [], [], [], [], [], [], [], null, []));
        }
    }
}
