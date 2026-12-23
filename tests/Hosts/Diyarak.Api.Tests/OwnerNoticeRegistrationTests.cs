using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

    [Fact]
    public void Enabled_notices_outside_development_require_the_sms_gateway()
    {
        using var factory = new ProductionFactory();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("OwnerNotices requires the HTTP SMS gateway", error.Message, StringComparison.Ordinal);
    }

    private sealed class DevelopmentFactory(bool enabled) : TestApiFactoryBase
    {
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
