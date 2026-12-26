using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>
/// A test that needs a PostgreSQL server (ADR-0134). It is skipped where none is named in
/// <c>DIYARAK_TEST_POSTGRES</c>, a connection string of a user who may create databases.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PostgreSqlFactAttribute : FactAttribute
{
    internal const string Variable = "DIYARAK_TEST_POSTGRES";

    public PostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"{Variable} names no PostgreSQL server.";
    }
}

/// <summary>A database of its own for the tests, made by the migrations and dropped afterwards.</summary>
public sealed class PostgreSqlDatabase : IAsyncLifetime
{
    private readonly string _name = $"diyarak_test_{Guid.NewGuid():N}";
    private ServiceProvider? _services;

    internal IServiceProvider Services => _services ?? throw new InvalidOperationException("There is no database.");

    public async Task InitializeAsync()
    {
        // xUnit makes the fixture even when it skips every test.
        if (Environment.GetEnvironmentVariable(PostgreSqlFactAttribute.Variable) is not { Length: > 0 } server)
            return;

        var connection = new NpgsqlConnectionStringBuilder(server) { Database = _name };
        _services = new ServiceCollection()
            .AddPostgreSqlPersistence(connection.ConnectionString)
            .BuildServiceProvider(validateScopes: true);

        await using AsyncServiceScope scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_services is null)
            return;

        await using (AsyncServiceScope scope = _services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.EnsureDeletedAsync();
        await _services.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseTests : ICollectionFixture<PostgreSqlDatabase>
{
    public const string Name = "PostgreSQL";
}
