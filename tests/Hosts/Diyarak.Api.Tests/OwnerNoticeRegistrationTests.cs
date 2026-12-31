using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OwnerNoticeRegistrationTests
{
    [Fact]
    public void Development_host_starts_with_notices_disabled_and_no_notifier_or_worker()
    {
        using var factory = new DevelopmentFactory(enabled: false);

        using HttpClient client = factory.CreateClient();

        Assert.Null(factory.Services.GetService<OwnerNoticeWorker>());
        using IServiceScope scope = factory.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<IOwnerNoticeNotifier>());
        Assert.Null(scope.ServiceProvider.GetService<SendOwnerNoticesUseCase>());
        // Decisions still record notices while sending is off.
        Assert.NotNull(scope.ServiceProvider.GetService<IOwnerNoticeOutbox>());
    }

    [Fact]
    public async Task Enabled_development_host_without_a_gateway_logs_notices_from_the_worker()
    {
        using var factory = new DevelopmentFactory(enabled: true);

        using HttpClient client = factory.CreateClient();

        using IServiceScope scope = factory.Services.CreateScope();
        Assert.IsType<LogOwnerNoticeNotifier>(scope.ServiceProvider.GetRequiredService<IOwnerNoticeNotifier>());
        Assert.NotNull(scope.ServiceProvider.GetService<SendOwnerNoticesUseCase>());
        await factory.Services.GetRequiredService<OwnerNoticeWorker>().RunOnceAsync(CancellationToken.None);
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 0)]
    public async Task Notices_wait_while_what_is_left_of_the_day_is_for_sign_in_codes(int sent, int runs)
    {
        var allowance = new SendingAllowance(0, 10, TimeProvider.System);
        for (int message = 0; message < sent; message++)
            allowance.Record();
        var outbox = new CountingOutbox();
        using var factory = new DevelopmentFactory(enabled: true, allowance, outbox);
        using HttpClient client = factory.CreateClient();

        await factory.Services.GetRequiredService<OwnerNoticeWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Equal(runs, outbox.Asked.Count);
        Assert.All(outbox.Asked, take => Assert.Equal(1, take));
    }

    private sealed class CountingOutbox : IOwnerNoticeOutbox
    {
        public List<int> Asked { get; } = [];

        public Task RecordAsync(Guid subjectId, OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<int> ExpireAsync(DateTimeOffset recordedBefore, DateTimeOffset processedAt, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<IReadOnlyList<OwnerNotice>> ListWaitingAsync(int take, CancellationToken cancellationToken = default)
        {
            Asked.Add(take);
            return Task.FromResult<IReadOnlyList<OwnerNotice>>([]);
        }

        public Task<bool> TryCompleteAsync(OwnerNotice notice, OwnerNoticeOutcome outcome, DateTimeOffset processedAt, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetOutcomeAsync(Guid noticeId, OwnerNoticeOutcome outcome, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public void Enabled_notices_outside_development_require_a_mail_server()
    {
        using var factory = new ProductionFactory();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("OwnerNotices requires a mail server", error.Message, StringComparison.Ordinal);
    }

    private sealed class DevelopmentFactory(bool enabled, SendingAllowance? allowance = null, IOwnerNoticeOutbox? outbox = null) : TestApiFactoryBase
    {
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            base.ConfigureTestServices(services);
            if (allowance is not null)
            {
                services.Replace(ServiceDescriptor.Singleton(allowance));
                // The test runs the worker itself, and by day the host would too.
                services.RemoveAll<IHostedService>();
            }

            if (outbox is not null)
                services.Replace(ServiceDescriptor.Singleton(outbox));
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["OwnerNotices:Enabled"] = enabled ? "true" : "false",
                    ["OwnerNotices:PortalUrl"] = "https://diyarak.app",
                }));
            builder.UseEnvironment(Environments.Development);
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            return base.CreateHost(builder);
        }
    }

    private sealed class ProductionFactory : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["OwnerNotices:Enabled"] = "true",
                    ["OwnerNotices:PortalUrl"] = "https://diyarak.app",
                }));
            builder.UseEnvironment(Environments.Production);
            return base.CreateHost(builder);
        }
    }
}
