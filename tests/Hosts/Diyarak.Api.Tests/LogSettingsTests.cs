using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Diyarak.Api.Tests;

/// <summary>In production each query was logged with its whole text, 97 % of the log (ADR-0153).</summary>
public sealed class LogSettingsTests
{
    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public void Queries_are_logged_in_Development_only(string environment, bool expected)
    {
        using var factory = new TestApiFactory(environment);
        ILoggerFactory loggers = factory.Services.GetRequiredService<ILoggerFactory>();

        ILogger queries = loggers.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command");

        Assert.Equal(expected, queries.IsEnabled(LogLevel.Information));
        Assert.True(queries.IsEnabled(LogLevel.Error));
        Assert.True(loggers.CreateLogger<RequestLoggingMiddleware>().IsEnabled(LogLevel.Information));
    }

    private sealed class TestApiFactory(string environment) : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                ["Authentication:Enabled"] = "false",
            }));
            return base.CreateHost(builder);
        }
    }
}
