using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Photos;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class DeleteAccountUseCaseTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private readonly InMemoryPhotoFileDeletions _queue = new();

    [Fact]
    public async Task Erased_account_has_its_photo_files_deleted()
    {
        var store = new ErasureStore(new AccountErasure(AccountErasureStatus.Erased, ["listings/a.jpg", "listings/b.webp"]));
        var storage = new Storage();

        Result result = await new DeleteAccountUseCase(store, new PhotoFileRemover(_queue, storage)).ExecuteAsync(UserId);

        Assert.True(result.IsSuccess);
        Assert.Equal([UserId], store.ErasedUsers);
        Assert.Equal(["listings/a.jpg", "listings/b.webp"], storage.Deleted);
    }

    [Theory]
    [InlineData(AccountErasureStatus.AgencyOwned, "market.account_delete.agency_owned")]
    [InlineData(AccountErasureStatus.ConcurrentModification, "market.account_delete.concurrent_modification")]
    public async Task Refused_erasure_returns_the_reason_and_deletes_no_files(AccountErasureStatus status, string code)
    {
        var storage = new Storage();

        Result result = await new DeleteAccountUseCase(
                new ErasureStore(new AccountErasure(status, ["listings/a.jpg"])),
                new PhotoFileRemover(_queue, storage))
            .ExecuteAsync(UserId);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Empty(storage.Deleted);
    }

    [Fact]
    public async Task Empty_user_identifier_is_rejected_without_touching_the_store()
    {
        var store = new ErasureStore(new AccountErasure(AccountErasureStatus.Erased, []));

        Result result = await new DeleteAccountUseCase(store, new PhotoFileRemover(_queue, new Storage())).ExecuteAsync(Guid.Empty);

        Assert.Equal(DeleteAccountErrors.InvalidRequest, result.Error);
        Assert.Empty(store.ErasedUsers);
    }

    [Fact]
    public async Task Files_are_deleted_even_when_the_request_was_cancelled_after_erasure()
    {
        using var cancellation = new CancellationTokenSource();
        var store = new ErasureStore(new AccountErasure(AccountErasureStatus.Erased, ["listings/a.jpg"]), cancellation);
        var storage = new Storage();

        Result result = await new DeleteAccountUseCase(store, new PhotoFileRemover(_queue, storage)).ExecuteAsync(UserId, cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(["listings/a.jpg"], storage.Deleted);
        Assert.All(storage.Tokens, token => Assert.False(token.CanBeCanceled));
    }

    [Fact]
    public async Task Storage_error_on_one_file_does_not_stop_the_others_or_fail_the_deletion()
    {
        string[] keys = ["listings/a.jpg", "listings/b.jpg", "listings/c.jpg"];
        foreach (string key in keys)
            await _queue.AddAsync(key, DateTimeOffset.UnixEpoch);
        var store = new ErasureStore(new AccountErasure(AccountErasureStatus.Erased, keys));
        var storage = new Storage { Failing = { ["listings/a.jpg"] = new IOException("disk"), ["listings/b.jpg"] = new UnauthorizedAccessException("denied") } };

        Result result = await new DeleteAccountUseCase(store, new PhotoFileRemover(_queue, storage)).ExecuteAsync(UserId);

        Assert.True(result.IsSuccess);
        Assert.Equal(["listings/a.jpg", "listings/b.jpg", "listings/c.jpg"], storage.Attempted);
        Assert.Equal(["listings/c.jpg"], storage.Deleted);
        Assert.Equal(["listings/a.jpg", "listings/b.jpg"], _queue.Queued.Keys);
    }

    private sealed class ErasureStore(AccountErasure outcome, CancellationTokenSource? cancelAfterErasure = null) : IAccountErasureStore
    {
        public List<Guid> ErasedUsers { get; } = [];

        public async Task<AccountErasure> EraseAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            ErasedUsers.Add(userId);
            if (cancelAfterErasure is not null)
                await cancelAfterErasure.CancelAsync();
            return outcome;
        }
    }

    private sealed class Storage : IListingPhotoStorage
    {
        public List<string> Deleted { get; } = [];

        public List<string> Attempted { get; } = [];

        public Dictionary<string, Exception> Failing { get; } = [];

        public List<CancellationToken> Tokens { get; } = [];

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Attempted.Add(key);
            if (Failing.TryGetValue(key, out Exception? failure))
                throw failure;

            Deleted.Add(key);
            Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }
    }
}
