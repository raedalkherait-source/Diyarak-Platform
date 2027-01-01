using System.Collections.Concurrent;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Photos of contractors' work (ADR-0215).</summary>
[Collection(DatabaseTests.Name)]
public sealed class ContractorPhotoTests(PostgreSqlDatabase database)
{
    internal static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
    private readonly PhotoFiles _files = new();

    [PostgreSqlFact]
    public async Task New_photos_of_a_published_profile_wait_for_a_moderator()
    {
        Contractor draft = await AddAsync(published: false);
        Assert.True((await UploadAsync(draft)).IsSuccess);
        Assert.Null((await FindAsync(draft.Id))!.Changes);

        Contractor published = await AddAsync(published: true);
        Assert.True((await UploadAsync(published, ReviewBeforePublicationMode.Off)).IsSuccess);
        Assert.Null((await FindAsync(published.Id))!.Changes);

        Guid second = (await UploadAsync(published)).Value.Id;
        Contractor noted = (await FindAsync(published.Id))!;
        Assert.Equal(ProfileChange.Photos, noted.Changes!.What);
        Assert.Equal(published.Version + 1, noted.Version);

        ContractorForModeration shown = await InScopeAsync(async services =>
            (await services.GetRequiredService<IContractorReportRepository>().ListAsync(ContractorModerationFilter.Changed, 0, 200)).Items.Single(item => item.Contractor.Id == published.Id));
        Assert.Equal(2, shown.PhotoIds.Count);
        Assert.Equal(second, shown.PhotoIds[1]);

        // Neither a listing nor a project with the same id has a part in them.
        Assert.Empty(await InScopeAsync(services => services.GetRequiredService<IListingPhotoRepository>().ListByListingAsync(published.Id)));
        Assert.Empty(await InScopeAsync(services => services.GetRequiredService<IProjectPhotoRepository>().ListByListingAsync(published.Id)));
    }

    [PostgreSqlFact]
    public async Task One_photo_sent_several_times_is_added_once_and_others_cannot_add_any()
    {
        Contractor contractor = await AddAsync(published: false);
        var photoId = Guid.NewGuid();
        Result<ListingPhoto>[] sent = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => UploadAsync(contractor, photoId: photoId)));
        Assert.All(sent, result => Assert.Equal(photoId, result.Value.Id));
        Assert.Single(_files.Files);

        Assert.Equal(ContractorErrors.NotFound, (await UploadAsync(contractor, owner: Guid.NewGuid())).Error);
        Assert.Single(await PhotosAsync(contractor.Id));
    }

    [PostgreSqlFact]
    public async Task A_deleted_profile_takes_its_photos_and_files_with_it()
    {
        Contractor contractor = await AddAsync(published: false);
        await UploadAsync(contractor);
        await UploadAsync(contractor);
        Assert.Equal(2, _files.Files.Count);

        Result[] deleted = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => InScopeAsync(services => new DeleteContractorUseCase(
            services.GetRequiredService<IContractorRepository>(),
            Remover(services)).ExecuteAsync(contractor.OwnerUserId, contractor.Id))));

        Assert.Single(deleted, result => result.IsSuccess);
        Assert.Empty(await PhotosAsync(contractor.Id));
        Assert.Empty(_files.Files);
        Assert.DoesNotContain(await QueuedAsync(), key => key.Contains(contractor.Id.ToString("N"), StringComparison.Ordinal));
    }

    [PostgreSqlFact]
    public async Task An_account_is_exported_with_its_photos_and_deleted_with_their_files()
    {
        Contractor contractor = await AddAsync(published: true);
        ListingPhoto photo = (await UploadAsync(contractor)).Value;
        // Waiting in the queue does not delete a file that is in use.
        Assert.DoesNotContain(photo.StorageKey, await QueuedAsync());

        AccountDataExport export = await InScopeAsync(services => services.GetRequiredService<IAccountDataExportStore>().ExportAsync(contractor.OwnerUserId, DateTimeOffset.UtcNow));
        Assert.Equal(photo.Id, Assert.Single(Assert.Single(export.Contractors).Photos).Id);

        AccountErasure erasure = await InScopeAsync(services => services.GetRequiredService<IAccountErasureStore>().EraseAsync(contractor.OwnerUserId));
        Assert.Contains(photo.StorageKey, erasure.PhotoStorageKeys);
        Assert.Empty(await PhotosAsync(contractor.Id));
        Assert.Contains(photo.StorageKey, await QueuedAsync());
    }

    private async Task<Contractor> AddAsync(bool published)
    {
        var contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "ورشة", null, "Aleppo", null, ContractorSpecialty.Painting, "+963912345678", DateTimeOffset.UtcNow);
        if (published)
            contractor.Publish();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TryAddAsync(contractor)));
        return (await FindAsync(contractor.Id))!;
    }

    private Task<Result<ListingPhoto>> UploadAsync(Contractor contractor, ReviewBeforePublicationMode mode = ReviewBeforePublicationMode.NewPublishers, Guid? photoId = null, Guid? owner = null) =>
        InScopeAsync(services => new UploadContractorPhotoUseCase(
            services.GetRequiredService<IContractorRepository>(),
            services.GetRequiredService<IContractorPhotoRepository>(),
            _files,
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System,
            services.GetRequiredService<IPhotoFileDeletionStore>(),
            Remover(services),
            new ContractorReviewPolicy(mode),
            services.GetRequiredService<IProfileChangeStore>()).ExecuteAsync(contractor.Id, owner ?? contractor.OwnerUserId, new MemoryStream(Png), photoId));

    private PhotoFileRemover Remover(IServiceProvider services) => new(services.GetRequiredService<IPhotoFileDeletionStore>(), _files);

    private Task<Contractor?> FindAsync(Guid contractorId) =>
        InScopeAsync(services => services.GetRequiredService<IContractorRepository>().FindByIdAsync(contractorId));

    private Task<IReadOnlyList<ListingPhoto>> PhotosAsync(Guid contractorId) =>
        InScopeAsync(services => services.GetRequiredService<IContractorPhotoRepository>().ListByListingAsync(contractorId));

    private Task<IReadOnlyList<string>> QueuedAsync() =>
        InScopeAsync(services => services.GetRequiredService<IPhotoFileDeletionStore>().ListAsync(DateTimeOffset.UtcNow.AddMinutes(1), null, 1000));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    internal sealed class PhotoFiles : IListingPhotoStorage
    {
        public ConcurrentDictionary<string, byte[]> Files { get; } = new();

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default)
        {
            Files[key] = content.ToArray();
            return Task.CompletedTask;
        }

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(Files.TryGetValue(key, out byte[]? content) ? new MemoryStream(content) : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Files.TryRemove(key, out _);
            return Task.CompletedTask;
        }
    }
}
