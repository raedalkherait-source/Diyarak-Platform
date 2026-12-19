using Diyarak.Market.Application.SavedSearches;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SavedSearchAlertRegistrationTests
{
    [Fact]
    public void Development_host_starts_with_alerts_disabled_and_no_notifier()
    {
        using var factory = new AlertsDisabledFactory();

        using HttpClient client = factory.CreateClient();

        Assert.Null(factory.Services.GetService<ISavedSearchAlertNotifier>());
        using IServiceScope scope = factory.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<SendSavedSearchAlertsUseCase>());
    }

    private sealed class AlertsDisabledFactory : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["SavedSearchAlerts:Enabled"] = "false" }));
            builder.UseEnvironment(Environments.Development);
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            return base.CreateHost(builder);
        }

        // The shared stubs supply a notifier; without one the host matches a real Development run.
        protected override void ConfigureTestServices(IServiceCollection services) =>
            services.RemoveAll<ISavedSearchAlertNotifier>();
    }
}
