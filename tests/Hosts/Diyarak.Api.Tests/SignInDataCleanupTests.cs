using Diyarak.Api.Authentication.Email;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SignInDataCleanupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Cleanup_is_on_by_default_every_hour()
    {
        var options = new SignInDataCleanupOptions();
        options.Validate();
        Assert.True(options.Enabled);
        Assert.Equal(60, options.IntervalMinutes);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(1441)]
    public void Invalid_intervals_are_rejected_unless_cleanup_is_off(int interval)
    {
        Assert.Throws<InvalidOperationException>(() => new SignInDataCleanupOptions { IntervalMinutes = interval }.Validate());
        new SignInDataCleanupOptions { Enabled = false, IntervalMinutes = interval }.Validate();
    }

    [Fact]
    public async Task The_worker_deletes_what_ended_a_day_ago()
    {
        var store = new RecordingStore();
        using var factory = new DevelopmentFactory(enabled: true, store);

        using HttpClient client = factory.CreateClient();
        Assert.Contains(factory.Services.GetServices<IHostedService>(), service => service is SignInDataCleanupWorker);

        await factory.Services.GetRequiredService<SignInDataCleanupWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(
            new (string, DateTimeOffset, int)[]
            {
                ("challenges", Now.AddDays(-1), PurgeStaleSignInDataUseCase.BatchSize),
                ("sessions", Now.AddDays(-1), PurgeStaleSignInDataUseCase.BatchSize),
                ("transfers", Now.AddDays(-30), PurgeStaleSignInDataUseCase.BatchSize),
            },
            store.Calls);
    }

    [Fact]
    public async Task A_failed_run_is_logged_and_left_for_the_next_tick()
    {
        var store = new RecordingStore { Fail = true };
        using var factory = new DevelopmentFactory(enabled: true, store);

        using HttpClient client = factory.CreateClient();
        SignInDataCleanupWorker worker = factory.Services.GetRequiredService<SignInDataCleanupWorker>();
        await worker.RunOnceAsync(CancellationToken.None);

        Assert.Single(store.Calls);
        // For the review panel (ADR-0306).
        BackgroundWorkRuns runs = factory.Services.GetRequiredService<BackgroundWorkRuns>();
        Assert.Equal([new FailingWork(SignInDataCleanupWorker.Work, 1, Now)], runs.Read());
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Equal(2, Assert.Single(runs.Read()).Failures);

        store.Fail = false;
        await worker.RunOnceAsync(CancellationToken.None);
        Assert.Empty(runs.Read());
    }

    [Fact]
    public void Disabled_cleanup_registers_no_worker()
    {
        using var factory = new DevelopmentFactory(enabled: false, new RecordingStore());

        using HttpClient client = factory.CreateClient();

        Assert.Null(factory.Services.GetService<SignInDataCleanupWorker>());
        Assert.DoesNotContain(factory.Services.GetServices<IHostedService>(), service => service is SignInDataCleanupWorker);
    }

    private sealed class RecordingStore : ISignInDataRetentionStore
    {
        public bool Fail { get; set; }

        public List<(string Table, DateTimeOffset Cutoff, int Limit)> Calls { get; } = [];

        public Task<int> DeleteChallengesIssuedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
            Record("challenges", cutoff, limit);

        public Task<int> DeleteSessionsEndedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
            Record("sessions", cutoff, limit);

        public Task<int> DeleteTransfersRequestedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
            Record("transfers", cutoff, limit);

        private Task<int> Record(string table, DateTimeOffset cutoff, int limit)
        {
            Calls.Add((table, cutoff, limit));
            return Fail ? throw new InvalidOperationException("database unavailable") : Task.FromResult(0);
        }
    }

    private sealed class DevelopmentFactory(bool enabled, RecordingStore store) : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["SignInDataCleanup:Enabled"] = enabled ? "true" : "false" }));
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
            services.RemoveAll<ISignInDataRetentionStore>();
            services.AddSingleton<ISignInDataRetentionStore>(store);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        }
    }
}
