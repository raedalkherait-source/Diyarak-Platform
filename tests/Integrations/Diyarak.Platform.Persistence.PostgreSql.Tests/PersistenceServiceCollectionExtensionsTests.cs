using Diyarak.Market.Application;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PersistenceServiceCollectionExtensionsTests
{
    [Theory]
    [InlineData("", PersistenceServiceCollectionExtensions.DefaultMaximumConnections)]
    [InlineData(";Maximum Pool Size=100", 100)]
    [InlineData(";MaxPoolSize=7", 7)]
    [InlineData(";Minimum Pool Size=2", PersistenceServiceCollectionExtensions.DefaultMaximumConnections)]
    public void Connections_are_limited_unless_the_settings_say_otherwise(string setting, int expected)
    {
        var services = new ServiceCollection();
        services.AddPostgreSqlPersistence($"Host=localhost;Database=test;Username=u;Password='a b;c'{setting}");
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        var used = new NpgsqlConnectionStringBuilder(scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.GetConnectionString());

        Assert.Equal(expected, used.MaxPoolSize);
        Assert.Equal("a b;c", used.Password);
    }

    [Fact]
    public void AddPostgreSqlPersistence_registers_application_ports()
    {
        var services = new ServiceCollection();

        services.AddPostgreSqlPersistence(
            "Host=localhost;Database=diyarak_registration_test");

        using ServiceProvider provider =
            services.BuildServiceProvider();

        using IServiceScope scope = provider.CreateScope();

        IExternalIdentityResolver resolver =
            scope.ServiceProvider
                .GetRequiredService<IExternalIdentityResolver>();

        IPropertyExistenceChecker checker =
            scope.ServiceProvider
                .GetRequiredService<IPropertyExistenceChecker>();

        IPropertyListingAuthorizationChecker
            listingAuthorizationChecker =
                scope.ServiceProvider.GetRequiredService<
                    IPropertyListingAuthorizationChecker>();

        IMarketPropertyRepository propertyRepository =
            scope.ServiceProvider
                .GetRequiredService<IMarketPropertyRepository>();

        IMarketListingRepository repository =
            scope.ServiceProvider
                .GetRequiredService<IMarketListingRepository>();

        IPublishedListingQuery publishedListingQuery =
            scope.ServiceProvider
                .GetRequiredService<IPublishedListingQuery>();

        IMarketTransactionRunner transactionRunner =
            scope.ServiceProvider
                .GetRequiredService<IMarketTransactionRunner>();

        Assert.IsType<PostgreSqlExternalIdentityResolver>(
            resolver);

        Assert.IsType<PostgreSqlPropertyExistenceChecker>(
            checker);

        Assert.IsType<PostgreSqlPropertyListingAuthorizationChecker>(
            listingAuthorizationChecker);

        Assert.IsType<PostgreSqlMarketPropertyRepository>(
            propertyRepository);

        Assert.IsType<PostgreSqlMarketListingRepository>(
            repository);

        Assert.IsType<PostgreSqlPublishedListingQuery>(
            publishedListingQuery);

        Assert.IsType<PostgreSqlMarketTransactionRunner>(
            transactionRunner);
    }
}
