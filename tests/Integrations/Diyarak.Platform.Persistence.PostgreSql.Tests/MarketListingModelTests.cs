using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class MarketListingModelTests
{
    [Fact]
    public void Model_contains_complete_market_listing_record()
    {
        var options =
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseNpgsql(
                    "Host=localhost;Database=diyarak_listing_model_test")
                .Options;

        using var context = new PlatformDbContext(options);

        var entityType = Assert.Single(
            context.Model.GetEntityTypes(),
            entity =>
                entity.ClrType.Name == "MarketListingRecord");

        Assert.Equal("market", entityType.GetSchema());
        Assert.Equal("listings", entityType.GetTableName());

        string[] expectedProperties =
        [
            "AvailableFromDate",
            "ClosedAt",
            "ClosureReason",
            "ConfirmationRequestedAt",
            "ConfirmedAt",
            "ModerationNote",
            "ContactAllowCalls",
            "ContactAllowWhatsApp",
            "Description",
            "ExpiredAt",
            "FirstPublishedAt",
            "Headline",
            "Id",
            "PriceAmount",
            "PriceCompared",
            "PriceCurrency",
            "PriceIsOnRequest",
            "PricePeriod",
            "PriceIsNegotiable",
            "PublisherUserId",
            "CreatedAt",
            "PublishingRole",
            "ReviewRequestedAt",
            "Status",
            "SubjectId",
            "SubjectType",
            "TextWords",
            "TransactionIntent",
            "Version",
        ];

        string[] actualProperties =
            entityType
                .GetProperties()
                .Select(property => property.Name)
                .Order()
                .ToArray();

        Assert.Equal(
            expectedProperties.Order(),
            actualProperties);

        var primaryKey = Assert.Single(
            entityType.FindPrimaryKey()!.Properties);

        Assert.Equal("Id", primaryKey.Name);

        var publicCollectionIndex = Assert.Single(
            entityType.GetIndexes(),
            index =>
                index.GetDatabaseName() ==
                "ix_market_listings_status_id");

        Assert.Collection(
            publicCollectionIndex.Properties,
            property => Assert.Equal("Status", property.Name),
            property => Assert.Equal("Id", property.Name));
        Assert.False(publicCollectionIndex.IsUnique);

        var newestFirstIndex = Assert.Single(
            entityType.GetIndexes(),
            index =>
                index.GetDatabaseName() ==
                "ix_market_listings_status_first_published_at");

        Assert.Equal(
            ["Status", "FirstPublishedAt", "Id"],
            newestFirstIndex.Properties.Select(property => property.Name));
        Assert.Equal(
            "first_published_at",
            entityType.FindProperty("FirstPublishedAt")!.GetColumnName());

        var staleFirstIndex = Assert.Single(
            entityType.GetIndexes(),
            index =>
                index.GetDatabaseName() ==
                "ix_market_listings_status_confirmed_at");

        Assert.Equal(
            ["Status", "ConfirmedAt"],
            staleFirstIndex.Properties.Select(property => property.Name));
        Assert.Equal(
            ("confirmed_at", "expired_at", "confirmation_requested_at"),
            (entityType.FindProperty("ConfirmedAt")!.GetColumnName(),
                entityType.FindProperty("ExpiredAt")!.GetColumnName(),
                entityType.FindProperty("ConfirmationRequestedAt")!.GetColumnName()));
        Assert.Equal(
            ["status = 2 OR confirmation_requested_at IS NULL", "(status IN (1, 6)) = (confirmed_at IS NULL)", "status = 3 OR expired_at IS NULL"],
            context.GetService<IDesignTimeModel>().Model.FindEntityType(entityType.ClrType)!.GetCheckConstraints()
                .Where(constraint => constraint.Name is "ck_market_listings_confirmation_requested_at" or "ck_market_listings_confirmed_at" or "ck_market_listings_expired_at")
                .OrderBy(constraint => constraint.Name, StringComparer.Ordinal)
                .Select(constraint => constraint.Sql));

        Assert.Equal("closed_at", entityType.FindProperty("ClosedAt")!.GetColumnName());
        Assert.Equal(
            "status = 4 OR closed_at IS NULL",
            context.GetService<IDesignTimeModel>().Model.FindEntityType(entityType.ClrType)!.GetCheckConstraints()
                .Single(constraint => constraint.Name == "ck_market_listings_closed_at").Sql);

        var statusProperty = entityType.FindProperty("Status");
        var versionProperty = entityType.FindProperty("Version");

        Assert.NotNull(statusProperty);
        Assert.False(statusProperty!.IsConcurrencyToken);
        Assert.NotNull(versionProperty);
        Assert.True(versionProperty!.IsConcurrencyToken);
    }
}
