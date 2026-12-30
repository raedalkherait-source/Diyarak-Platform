using Diyarak.Api.ModeratorReminders;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Messaging.Smtp;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ModeratorReminderRegistrationTests
{
    [Fact]
    public void Reminders_are_off_unless_they_are_turned_on()
    {
        using var factory = new DevelopmentFactory(enabled: false);
        using HttpClient client = factory.CreateClient();

        Assert.False(new ModeratorReminderOptions().Enabled);
        Assert.Null(factory.Services.GetService<ModeratorReminderWorker>());
        using IServiceScope scope = factory.Services.CreateScope();
        Assert.Null(scope.ServiceProvider.GetService<RemindModeratorsUseCase>());
    }

    [Fact]
    public async Task Development_without_a_gateway_writes_reminders_to_the_log()
    {
        using var factory = new DevelopmentFactory(enabled: true);
        using HttpClient client = factory.CreateClient();

        using IServiceScope scope = factory.Services.CreateScope();
        Assert.IsType<LogModeratorReminderSender>(scope.ServiceProvider.GetRequiredService<IModeratorReminderSender>());
        Assert.NotNull(scope.ServiceProvider.GetService<RemindModeratorsUseCase>());
        // There is no database here; the worker survives that.
        await factory.Services.GetRequiredService<ModeratorReminderWorker>().RunOnceAsync(CancellationToken.None);
    }

    [Fact]
    public void Production_requires_the_sms_gateway()
    {
        using var factory = new ProductionFactory();

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("ModeratorReminders requires a mail server", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_message_gives_the_number_and_leads_to_the_panel()
    {
        EmailMessage message = new ModeratorReminderOptions { PortalUrl = new Uri("https://diyarak.app") }.Message(9999);

        Assert.Contains("9999", message.Subject, StringComparison.Ordinal);
        Assert.Equal("https://diyarak.app/admin", message.Link?.AbsoluteUri);
    }

    [Theory]
    [InlineData(-1, 21, "https://diyarak.app")]
    [InlineData(21, 10, "https://diyarak.app")]
    [InlineData(10, 25, "https://diyarak.app")]
    [InlineData(10, 21, null)]
    [InlineData(10, 21, "/admin")]
    public void Invalid_settings_stop_the_start_unless_reminders_are_off(int start, int end, string? portal)
    {
        Uri? url = portal is null ? null : new Uri(portal, portal[0] == '/' ? UriKind.Relative : UriKind.Absolute);

        Assert.Throws<InvalidOperationException>(() => new ModeratorReminderOptions { Enabled = true, WindowStartHour = start, WindowEndHour = end, PortalUrl = url }.Validate());
        new ModeratorReminderOptions { WindowStartHour = start, WindowEndHour = end, PortalUrl = url }.Validate();
    }

    private sealed class DevelopmentFactory(bool enabled) : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ModeratorReminders:Enabled"] = enabled ? "true" : "false",
                    ["ModeratorReminders:PortalUrl"] = "https://diyarak.app",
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
                    ["ModeratorReminders:Enabled"] = "true",
                    ["ModeratorReminders:PortalUrl"] = "https://diyarak.app",
                }));
            builder.UseEnvironment(Environments.Production);
            return base.CreateHost(builder);
        }
    }
}
