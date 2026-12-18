using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class MigrationIntegrityTests
{
    [Fact]
    public void Every_migration_class_is_discovered_by_ef()
    {
        using PlatformDbContext context = CreateContext();

        string[] discovered = [.. context.Database.GetMigrations()];

        // A migration without [DbContext] and [Migration] attributes compiles but is
        // silently skipped by Migrate() and by the production migrations bundle.
        string[] undiscovered =
        [
            .. typeof(PlatformDbContext).Assembly.GetTypes()
                .Where(type => type.IsSubclassOf(typeof(Migration)) && !type.IsAbstract)
                .Where(type => !discovered.Any(id => id.EndsWith("_" + type.Name, StringComparison.Ordinal)))
                .Select(type => type.Name),
        ];

        Assert.Empty(undiscovered);
    }

    [Fact]
    public void Model_snapshot_matches_current_model()
    {
        using PlatformDbContext context = CreateContext();

        Assert.False(
            context.Database.HasPendingModelChanges(),
            "The model has changes that no migration captures; add a migration and update the snapshot.");
    }

    private static PlatformDbContext CreateContext() =>
        new(
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseNpgsql("Host=localhost;Database=diyarak_migration_test")
                .Options);
}
