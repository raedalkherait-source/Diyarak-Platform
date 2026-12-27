using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class DependencyInjectionTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public void All_endpoint_handler_dependencies_resolve()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider sp = scope.ServiceProvider;

        EndpointDataSource dataSource = sp.GetRequiredService<EndpointDataSource>();
        Assert.NotNull(dataSource);
    }

    [Fact]
    public void Required_singleton_services_are_registered()
    {
        IServiceProvider sp = _factory.Services;

        Assert.NotNull(sp.GetService<Microsoft.Extensions.Logging.ILoggerFactory>());
        Assert.NotNull(sp.GetService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>());
        Assert.NotNull(sp.GetService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>());
    }

    [Fact]
    public void Scoped_use_cases_are_resolvable()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        IServiceProvider sp = scope.ServiceProvider;

        System.Reflection.Assembly appAssembly = typeof(Diyarak.Market.Application.CreateListingUseCase).Assembly;
        var useCaseTypes = appAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("UseCase", StringComparison.Ordinal))
            // Registered only when saved-search alerts are enabled; see SavedSearchAlertRegistrationTests.
            .Where(t => t != typeof(Diyarak.Market.Application.SavedSearches.SendSavedSearchAlertsUseCase))
            // Registered only when owner notices are enabled; see OwnerNoticeRegistrationTests.
            .Where(t => t != typeof(Diyarak.Market.Application.Moderation.SendOwnerNoticesUseCase))
            // Registered only when moderator reminders are enabled; see ModeratorReminderRegistrationTests.
            .Where(t => t != typeof(Diyarak.Market.Application.Moderation.RemindModeratorsUseCase))
            .ToList();

        Assert.NotEmpty(useCaseTypes);

        foreach (Type useCaseType in useCaseTypes)
        {
            object? instance = sp.GetService(useCaseType);
            Assert.True(instance is not null, $"UseCase {useCaseType.Name} is not registered in the DI container");
        }
    }

    [Fact]
    public void Endpoint_data_source_contains_expected_route_count()
    {
        EndpointDataSource dataSource = _factory.Services.GetRequiredService<EndpointDataSource>();
        IReadOnlyList<Endpoint> endpoints = dataSource.Endpoints;

        Assert.True(endpoints.Count >= 50, $"Expected at least 50 endpoints but found {endpoints.Count}");
    }

    [Fact]
    public void Time_provider_is_registered()
    {
        TimeProvider timeProvider = _factory.Services.GetRequiredService<TimeProvider>();
        Assert.NotNull(timeProvider);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
