using System.Reflection;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>What only a PostgreSQL server can tell about the migrations and the queries (ADR-0134).</summary>
[Collection(DatabaseTests.Name)]
public sealed class StoredQueriesTests(PostgreSqlDatabase database)
{
    /// <summary>How methods begin that read, or that change only rows with an id, of which there are none.</summary>
    private static readonly string[] QueryNames =
    [
        "List", "Find", "Count", "Get", "Sum", "Search", "Was", "Has", "Exists", "Contains", "Export", "Is", "Can",
        "Delete", "Erase", "Remove", "Revoke", "Mark", "Set", "TryDelete", "TryClose",
    ];

    [PostgreSqlFact]
    public async Task The_migrations_make_the_tables_that_the_code_expects()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        PlatformDbContext context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [PostgreSqlFact]
    public async Task PostgreSql_can_run_every_query()
    {
        Type[] services =
        [
            .. new ServiceCollection().AddPostgreSqlPersistence("Host=none")
                .Select(service => service.ServiceType)
                .Where(type => type.IsInterface && type.Namespace?.StartsWith("Diyarak.", StringComparison.Ordinal) == true),
        ];
        List<string> failures = [];
        int queries = 0;

        foreach (Type service in services)
        {
            foreach (MethodInfo method in service.GetMethods().Where(method => Array.Exists(QueryNames, name => method.Name.StartsWith(name, StringComparison.Ordinal))))
            {
                await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
                try
                {
                    object?[] arguments = [.. method.GetParameters().Select(parameter => Sample(parameter.ParameterType, parameter.Name!))];
                    await (Task)method.Invoke(scope.ServiceProvider.GetRequiredService(service), arguments)!;
                    queries++;
                }
                catch (Exception exception)
                {
                    failures.Add($"{service.Name}.{method.Name}: {(exception.InnerException ?? exception).Message}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        Assert.True(queries > 50, $"Only {queries} queries were found.");
    }

    /// <summary>A value for each parameter. Everything optional is given, so that every condition is part of the query.</summary>
    private static object? Sample(Type type, string name)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type.IsEnum)
            return Enum.GetValues(type).GetValue(0);

        return type switch
        {
            _ when type == typeof(Guid) => Guid.NewGuid(),
            _ when type == typeof(bool) => true,
            _ when type == typeof(long) => 1L,
            _ when type == typeof(int) => name == "skip" ? 0 : 10,
            _ when type == typeof(string) => "حلب",
            _ when type == typeof(DateTimeOffset) => DateTimeOffset.UtcNow,
            _ when type == typeof(DateOnly) => DateOnly.FromDateTime(DateTime.UtcNow),
            _ when type == typeof(CancellationToken) => CancellationToken.None,
            _ when type == typeof(EmailAddress) => EmailAddress.Create("u963933123456@example.test"),
            _ when type == typeof(PhoneNumber) => PhoneNumber.Create("+963944111222"),
            _ when type == typeof(ExternalIdentity) => new ExternalIdentity("issuer", "subject"),
            _ when type == typeof(ListingPhoto) => new ListingPhoto(Guid.NewGuid(), Guid.NewGuid(), "k", ListingPhotoFormat.Jpeg, 1, 0, DateTimeOffset.UtcNow),
            _ when type == typeof(OwnedListingFilter) => new OwnedListingFilter(ListingStatus.Draft, "شقة حلب"),
            _ when type == typeof(PublishedListingSearchCriteria) => Everything,
            _ when type.IsAssignableFrom(typeof(Guid[])) => new[] { Guid.NewGuid(), Guid.NewGuid() },
            _ when type.IsAssignableFrom(typeof(string[])) => new[] { "حلب" },
            _ when type.IsAssignableFrom(typeof(ModerationLogAction[])) => Enum.GetValues<ModerationLogAction>(),
            _ => throw new NotSupportedException($"Add a sample for {type}."),
        };
    }

    private static PublishedListingSearchCriteria Everything => new(
        [TransactionIntent.Sell],
        new PublishedListingPriceSearchCriteria(1, 100_000, Currency.Usd),
        new PublishedPropertySearchCriteria(
            [PropertyCategory.Apartment],
            [Enum.GetValues<CommercialPropertySubtype>()[0]],
            new PublishedPropertyLocationSearchCriteria("حلب", "1000", [SyrianGovernorate.Aleppo], "الفرقان"),
            new PublishedAreaSearchCriteria(10, 500, Enum.GetValues<AreaUnit>()[0]),
            new PublishedPropertyRoomSearchCriteria(new PublishedDecimalRange(1, 9), new PublishedIntegerRange(1, 9), new PublishedIntegerRange(1, 9)),
            [Enum.GetValues<FurnishingQuality>()[0]],
            [Enum.GetValues<PropertyFeature>()[0]],
            new PublishedIntegerRange(1950, 2020),
            new PublishedIntegerRange(0, 3),
            [Enum.GetValues<LegalTitleType>()[0]],
            [Enum.GetValues<FinishingLevel>()[0]],
            new PublishedIntegerRange(0, 9)))
    {
        PublishedAfter = DateTimeOffset.UtcNow.AddDays(-1),
        PublisherUserId = Guid.NewGuid(),
        MapArea = new PublishedMapArea(33, 36, 34, 37),
    };
}
