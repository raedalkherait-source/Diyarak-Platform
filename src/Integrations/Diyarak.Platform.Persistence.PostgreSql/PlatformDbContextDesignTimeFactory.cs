using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Diyarak.Platform.Persistence.PostgreSql;

// Lets `dotnet ef` (including the production migrations bundle) build the context without
// starting the API host, whose startup validation fails when email or token settings are absent.
// The bundle is given the real connection string with --connection at run time.
internal sealed class PlatformDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=design-time;Database=design-time";

        return new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseNpgsql(connectionString)
                .Options);
    }
}
