using Diyarak.Api.PhotoFiles;
using Diyarak.Market.Application.Photos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class PhotoFileCleanupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Cleanup_is_on_by_default_every_hour()
    {
        var options = new PhotoFileCleanupOptions();
        options.Validate();
        Assert.True(options.Enabled);
        Assert.Equal(60, options.IntervalMinutes);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(1441)]
    public void Invalid_intervals_are_rejected_unless_cleanup_is_off(int interval)
    {
        Assert.Throws<InvalidOperationException>(() => new PhotoFileCleanupOptions { IntervalMinutes = interval }.Validate());
        new PhotoFileCleanupOptions { Enabled = false, IntervalMinutes = interval }.Validate();
    }

    [Fact]
    public async Task The_worker_deletes_queued_files_and_keeps_what_the_storage_refuses()
    {
        var queue = new InMemoryPhotoFileDeletions();
        queue.Queued["listings/a.jpg"] = Now.AddHours(-2);
        queue.Queued["listings/refused.jpg"] = Now.AddHours(-2);
        queue.Queued["listings/new.jpg"] = Now;
        using var factory = new DevelopmentFactory(enabled: true, queue);

        using HttpClient client = factory.CreateClient();
        Assert.Contains(factory.Services.GetServices<IHostedService>(), service => service is PhotoFileCleanupWorker);
        await factory.Services.GetRequiredService<PhotoFileCleanupWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(["listings/a.jpg"], factory.Storage.Deleted);
        Assert.Equal(["listings/new.jpg", "listings/refused.jpg"], queue.Queued.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_failed_run_is_logged_and_left_for_the_next_tick()
    {
        var queue = new InMemoryPhotoFileDeletions { Fail = true };
        using var factory = new DevelopmentFactory(enabled: true, queue);

        using HttpClient client = factory.CreateClient();
        await factory.Services.GetRequiredService<PhotoFileCleanupWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(1, queue.Lists);
    }

    [Fact]
    public void Disabled_cleanup_registers_no_worker()
    {
        using var factory = new DevelopmentFactory(enabled: false, new InMemoryPhotoFileDeletions());

        using HttpClient client = factory.CreateClient();

        Assert.Null(factory.Services.GetService<PhotoFileCleanupWorker>());
        Assert.DoesNotContain(factory.Services.GetServices<IHostedService>(), service => service is PhotoFileCleanupWorker);
    }

    private sealed class RefusingStorage : IListingPhotoStorage
    {
        public List<string> Deleted { get; } = [];

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            if (key.Contains("refused", StringComparison.Ordinal))
                throw new IOException("disk");

            Deleted.Add(key);
            return Task.CompletedTask;
        }
    }

    private sealed class DevelopmentFactory(bool enabled, InMemoryPhotoFileDeletions queue) : TestApiFactoryBase
    {
        public RefusingStorage Storage { get; } = new();

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["PhotoFileCleanup:Enabled"] = enabled ? "true" : "false" }));
            builder.UseEnvironment(Environments.Development);
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IPhotoFileDeletionStore>();
            services.AddSingleton<IPhotoFileDeletionStore>(queue);
            services.RemoveAll<IListingPhotoStorage>();
            services.AddSingleton<IListingPhotoStorage>(Storage);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        }
    }
}
