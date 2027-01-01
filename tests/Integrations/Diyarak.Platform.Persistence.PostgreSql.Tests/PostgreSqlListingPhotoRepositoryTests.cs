using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlListingPhotoRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Photos_round_trip_in_position_order_and_group_by_listing()
    {
        string database = Guid.NewGuid().ToString();
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(context);
            Assert.True(await repository.TryAddAsync(CreatePhoto(first, 1, ListingPhotoFormat.Png)));
            Assert.True(await repository.TryAddAsync(CreatePhoto(first, 0, ListingPhotoFormat.Jpeg)));
            Assert.True(await repository.TryAddAsync(CreatePhoto(second, 0, ListingPhotoFormat.Webp)));
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(context);

            IReadOnlyList<ListingPhoto> photos = await repository.ListByListingAsync(first);
            Assert.Equal([0, 1], photos.Select(photo => photo.Position));
            Assert.Equal(ListingPhotoFormat.Jpeg, photos[0].Format);
            Assert.Equal(Now, photos[0].UploadedAt);

            IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>> grouped =
                await repository.ListByListingsAsync([first, second, Guid.NewGuid()]);
            Assert.Equal(2, grouped[first].Count);
            Assert.Single(grouped[second]);
            Assert.Equal(2, grouped.Count);

            Assert.Empty(await repository.ListByListingsAsync([]));

            ListingPhoto found = (await repository.FindAsync(first, photos[1].Id))!;
            Assert.Equal(photos[1].StorageKey, found.StorageKey);
            Assert.Null(await repository.FindAsync(second, photos[1].Id));

            await repository.DeleteAsync(found);
            Assert.Single(await repository.ListByListingAsync(first));
        }
    }

    [Fact]
    public async Task Recording_a_photo_takes_its_file_out_of_the_deletion_queue_and_deleting_it_queues_it()
    {
        string database = Guid.NewGuid().ToString();
        ListingPhoto photo = CreatePhoto(Guid.NewGuid(), 0, ListingPhotoFormat.Jpeg);
        await using PlatformDbContext context = CreateContext(database);
        var repository = new PostgreSqlListingPhotoRepository(context);
        var queue = new PostgreSqlPhotoFileDeletionStore(context);

        await queue.AddAsync(photo.StorageKey, Now);
        Assert.Equal([photo.StorageKey], await queue.ListAsync(Now.AddTicks(1), null, 10));
        Assert.True(await repository.TryAddAsync(photo));
        Assert.Empty(await context.MarketPhotoFileDeletions.ToListAsync());

        await repository.DeleteAsync(photo);
        Assert.Equal(photo.StorageKey, Assert.Single(await context.MarketPhotoFileDeletions.ToListAsync()).StorageKey);
    }

    [Fact]
    public async Task Deletion_queue_lists_old_keys_in_pages_and_never_a_file_in_use()
    {
        string database = Guid.NewGuid().ToString();
        ListingPhoto used = CreatePhoto(Guid.NewGuid(), 0, ListingPhotoFormat.Jpeg);
        await using PlatformDbContext context = CreateContext(database);
        var queue = new PostgreSqlPhotoFileDeletionStore(context);
        Assert.True(await new PostgreSqlListingPhotoRepository(context).TryAddAsync(used));

        foreach (string key in (string[])["c", "a", "b", used.StorageKey])
            await queue.AddAsync(key, Now.AddHours(-1));
        await queue.AddAsync("new", Now);

        Assert.Equal(["a", "b"], await queue.ListAsync(Now, null, 2));
        Assert.Equal(["c"], await queue.ListAsync(Now, "b", 2));

        await queue.RemoveAsync("a");
        await queue.RemoveAsync("a");
        Assert.Equal(["b", "c"], await queue.ListAsync(Now, null, 9));
    }

    [Fact]
    public async Task System_status_reads_the_script_s_backups_and_counts_old_files_not_in_use()
    {
        ListingPhoto used = CreatePhoto(Guid.NewGuid(), 0, ListingPhotoFormat.Jpeg);
        await using PlatformDbContext context = CreateContext(Guid.NewGuid().ToString());
        var store = new PostgreSqlSystemStatusStore(context);
        Assert.Equal(new BackupStates(null, null), await store.GetBackupsAsync());

        Assert.True(await new PostgreSqlListingPhotoRepository(context).TryAddAsync(used));
        // The kinds the scripts and the API write.
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "db", SucceededAt = Now, DueAt = Now.AddHours(26) });
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "media", SucceededAt = Now.AddDays(-1), DueAt = Now });
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "offsite", SucceededAt = Now.AddDays(-2), DueAt = Now.AddDays(-1) });
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "update", SucceededAt = Now.AddDays(-3), DueAt = Now.AddDays(37) });
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "monitor", SucceededAt = Now.AddHours(-1), DueAt = Now.AddHours(5) });
        context.MarketBackupStates.Add(new MarketBackupStateRecord { Kind = "verify", SucceededAt = Now.AddDays(-4), DueAt = Now.AddDays(5) });
        await context.SaveChangesAsync();
        var queue = new PostgreSqlPhotoFileDeletionStore(context);
        await queue.AddAsync(used.StorageKey, Now.AddHours(-9));
        await queue.AddAsync("old", Now.AddHours(-9));
        await queue.AddAsync("new", Now);

        Assert.Equal(new BackupStates(new BackupState(Now, Now.AddHours(26)), new BackupState(Now.AddDays(-1), Now), new BackupState(Now.AddDays(-2), Now.AddDays(-1)), new BackupState(Now.AddDays(-3), Now.AddDays(37)), new BackupState(Now.AddHours(-1), Now.AddHours(5)), new BackupState(Now.AddDays(-4), Now.AddDays(5))), await store.GetBackupsAsync());
        Assert.Equal(1, await store.CountPhotoFileDeletionsAsync(Now));
    }

    [Fact]
    public void Model_enforces_unique_position_and_storage_key()
    {
        var options = new DbContextOptionsBuilder<PlatformDbContext>()
            .UseNpgsql("Host=localhost;Database=diyarak_model_test")
            .Options;

        using var context = new PlatformDbContext(options);
        var entity = context.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(MarketListingPhotoRecord))!;

        Assert.Equal("market", entity.GetSchema());
        Assert.Equal("listing_photos", entity.GetTableName());
        Assert.Contains(
            entity.GetIndexes(),
            index => index.IsUnique &&
                index.Properties.Select(property => property.Name).SequenceEqual(
                    [nameof(MarketListingPhotoRecord.ListingId), nameof(MarketListingPhotoRecord.Position)]));
        Assert.Contains(
            entity.GetIndexes(),
            index => index.IsUnique &&
                index.Properties.Single().Name == nameof(MarketListingPhotoRecord.StorageKey));
        Assert.Contains(
            entity.GetCheckConstraints(),
            constraint => constraint.Name == "ck_market_listing_photos_position_range" &&
                constraint.Sql == $"position >= 0 AND position < {2 * ListingPhoto.MaximumPhotosPerListing}");
    }

    [Fact]
    public async Task Reorder_numbers_the_photos_in_the_given_order_and_refuses_an_outdated_one()
    {
        string database = Guid.NewGuid().ToString();
        Guid listingId = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        ListingPhoto[] photos = [CreatePhoto(listingId, 0, ListingPhotoFormat.Jpeg), CreatePhoto(listingId, 3, ListingPhotoFormat.Png), CreatePhoto(listingId, 7, ListingPhotoFormat.Webp)];
        ListingPhoto unrelated = CreatePhoto(other, 0, ListingPhotoFormat.Jpeg);

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(context);
            foreach (ListingPhoto photo in photos.Append(unrelated))
                Assert.True(await repository.TryAddAsync(photo));
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(context);

            Assert.True(await repository.TryReorderAsync(listingId, [photos[2].Id, photos[0].Id, photos[1].Id]));
            Assert.False(await repository.TryReorderAsync(listingId, [photos[0].Id, photos[1].Id]));
            Assert.False(await repository.TryReorderAsync(listingId, [photos[0].Id, photos[1].Id, unrelated.Id]));
            Assert.True(await repository.TryReorderAsync(other, [unrelated.Id]));
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(context);
            IReadOnlyList<ListingPhoto> reordered = await repository.ListByListingAsync(listingId);

            Assert.Equal([photos[2].Id, photos[0].Id, photos[1].Id], reordered.Select(photo => photo.Id));
            Assert.Equal([0, 1, 2], reordered.Select(photo => photo.Position));
            Assert.Equal(0, Assert.Single(await repository.ListByListingAsync(other)).Position);
        }
    }

    [Fact]
    public async Task Reorder_saves_nothing_when_a_photo_was_deleted_meanwhile()
    {
        string database = Guid.NewGuid().ToString();
        Guid listingId = Guid.NewGuid();
        ListingPhoto first = CreatePhoto(listingId, 0, ListingPhotoFormat.Jpeg);
        ListingPhoto second = CreatePhoto(listingId, 1, ListingPhotoFormat.Png);

        await using (PlatformDbContext seed = CreateContext(database))
        {
            var repository = new PostgreSqlListingPhotoRepository(seed);
            Assert.True(await repository.TryAddAsync(first));
            Assert.True(await repository.TryAddAsync(second));
        }

        // Another request deletes a photo after the reorder loaded them and before it saves.
        await using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseInMemoryDatabase(database)
                .AddInterceptors(new DeleteBeforeFirstSave(database, first))
                .Options);

        Assert.False(await new PostgreSqlListingPhotoRepository(context).TryReorderAsync(listingId, [second.Id, first.Id]));
        Assert.Empty(context.ChangeTracker.Entries());

        await using PlatformDbContext check = CreateContext(database);
        Assert.Equal(1, Assert.Single(await new PostgreSqlListingPhotoRepository(check).ListByListingAsync(listingId)).Position);
    }

    private sealed class DeleteBeforeFirstSave(string database, ListingPhoto photo) : SaveChangesInterceptor
    {
        private bool _deleted;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_deleted)
            {
                _deleted = true;
                await using PlatformDbContext other = CreateContext(database);
                await new PostgreSqlListingPhotoRepository(other).DeleteAsync(photo, cancellationToken);
            }

            return result;
        }
    }

    [Fact]
    public void Persistence_registers_photo_repository()
    {
        var services = new ServiceCollection();
        services.AddPostgreSqlPersistence("Host=localhost;Database=diyarak_di_test");

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        Assert.IsType<PostgreSqlListingPhotoRepository>(
            scope.ServiceProvider.GetRequiredService<IListingPhotoRepository>());
    }

    private static ListingPhoto CreatePhoto(Guid listingId, int position, ListingPhotoFormat format)
    {
        Guid id = Guid.NewGuid();
        return new ListingPhoto(
            id,
            listingId,
            ListingPhoto.CreateStorageKey(listingId, id, format),
            format,
            100 + position,
            position,
            Now);
    }

    private static PlatformDbContext CreateContext(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
