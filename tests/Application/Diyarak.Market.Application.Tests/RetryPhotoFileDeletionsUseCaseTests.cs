using Diyarak.Market.Application.Photos;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class RetryPhotoFileDeletionsUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryPhotoFileDeletions _queue = new();
    private readonly Storage _storage = new();

    [Fact]
    public async Task Files_queued_an_hour_ago_go_and_failures_stay_queued_for_the_next_run()
    {
        await _queue.AddAsync("listings/a.jpg", Now.AddHours(-2));
        await _queue.AddAsync("listings/b.jpg", Now.AddHours(-2));
        await _queue.AddAsync("listings/uploading.jpg", Now - RetryPhotoFileDeletionsUseCase.Delay);
        _storage.Refused.Add("listings/a.jpg");

        Assert.Equal(new PhotoFileRetry(1, 1), await RunAsync());
        Assert.Equal(["listings/b.jpg"], _storage.Deleted);
        Assert.Equal(["listings/a.jpg", "listings/uploading.jpg"], _queue.Queued.Keys);

        _storage.Refused.Clear();
        Assert.Equal(new PhotoFileRetry(1, 0), await RunAsync());
        Assert.Equal(["listings/uploading.jpg"], _queue.Queued.Keys);
    }

    [Fact]
    public async Task A_full_batch_of_failures_does_not_hold_up_the_files_after_it()
    {
        for (int i = 0; i < RetryPhotoFileDeletionsUseCase.BatchSize; i++)
        {
            string key = $"listings/a{i:D4}.jpg";
            await _queue.AddAsync(key, Now.AddDays(-1));
            _storage.Refused.Add(key);
        }

        await _queue.AddAsync("listings/b.jpg", Now.AddDays(-1));

        Assert.Equal(new PhotoFileRetry(1, RetryPhotoFileDeletionsUseCase.BatchSize), await RunAsync());
        Assert.Equal(["listings/b.jpg"], _storage.Deleted);
    }

    private Task<PhotoFileRetry> RunAsync() =>
        new RetryPhotoFileDeletionsUseCase(_queue, new PhotoFileRemover(_queue, _storage), new FakeTimeProvider(Now)).ExecuteAsync();

    private sealed class Storage : IListingPhotoStorage
    {
        public HashSet<string> Refused { get; } = [];

        public List<string> Deleted { get; } = [];

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            if (Refused.Contains(key))
                throw new IOException("disk");

            Deleted.Add(key);
            return Task.CompletedTask;
        }
    }
}
