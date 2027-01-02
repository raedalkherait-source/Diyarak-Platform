using System.Collections.Concurrent;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Photos of off-plan projects (ADR-0209).</summary>
[Collection(DatabaseTests.Name)]
public sealed class ProjectPhotoTests(PostgreSqlDatabase database)
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
    private readonly PhotoFiles _files = new();

    [PostgreSqlFact]
    public async Task New_photos_of_a_published_project_wait_for_a_moderator()
    {
        (Agency agency, OffPlanProject project) = await AddProjectAsync(published: false);
        Assert.True((await UploadAsync(agency.OwnerUserId, project.Id)).IsSuccess);
        Assert.Null((await FindAsync(project.Id))!.Changes);

        (agency, project) = await AddProjectAsync(published: true);
        Assert.True((await UploadAsync(agency.OwnerUserId, project.Id, ReviewBeforePublicationMode.Off)).IsSuccess);
        Assert.Null((await FindAsync(project.Id))!.Changes);

        Guid first = (await UploadAsync(agency.OwnerUserId, project.Id)).Value.Id;
        OffPlanProject noted = (await FindAsync(project.Id))!;
        Assert.Equal(ProfileChange.Photos, noted.Changes!.What);
        Assert.Equal(project.Version + 1, noted.Version);

        // Another photo keeps the time of the first change, and what else was changed.
        await UploadAsync(agency.OwnerUserId, project.Id);
        ProfileChanges again = (await FindAsync(project.Id))!.Changes!;
        Assert.Equal(noted.Changes.FirstAt, again.FirstAt);
        Assert.True(again.LastAt > noted.Changes.LastAt);

        ProjectForModeration shown = await InScopeAsync(async services =>
            (await services.GetRequiredService<IProjectReportRepository>().ListAsync(ProjectModerationFilter.Changed, 0, 200)).Items.Single(item => item.Project.Id == project.Id));
        Assert.Equal(3, shown.PhotoIds.Count);
        Assert.Equal(first, shown.PhotoIds[1]);
    }

    [PostgreSqlFact]
    public async Task One_photo_sent_several_times_is_added_once_and_the_order_is_kept()
    {
        (Agency agency, OffPlanProject project) = await AddProjectAsync(published: true);
        var photoId = Guid.NewGuid();
        Result<ListingPhoto>[] sent = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => UploadAsync(agency.OwnerUserId, project.Id, photoId: photoId)));
        Assert.All(sent, result => Assert.Equal(photoId, result.Value.Id));
        Assert.Single(_files.Files);

        Guid second = (await UploadAsync(agency.OwnerUserId, project.Id)).Value.Id;
        Assert.True((await InScopeAsync(services => new ReorderProjectPhotosUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            services.GetRequiredService<IProjectPhotoRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>()).ExecuteAsync(project.Id, agency.OwnerUserId, [second, photoId]))).IsSuccess);
        Assert.Equal([second, photoId], (await PhotosAsync(project.Id)).Select(photo => photo.Id));

        // A listing with the same id has no part in them.
        Assert.Empty(await InScopeAsync(services => services.GetRequiredService<IListingPhotoRepository>().ListByListingAsync(project.Id)));
    }

    [PostgreSqlFact]
    public async Task A_deleted_project_takes_its_photos_and_files_with_it()
    {
        (Agency agency, OffPlanProject project) = await AddProjectAsync(published: false);
        await UploadAsync(agency.OwnerUserId, project.Id);
        await UploadAsync(agency.OwnerUserId, project.Id);
        Assert.Equal(2, _files.Files.Count);

        Result[] deleted = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => InScopeAsync(services => new DeleteOffPlanProjectUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            Remover(services)).ExecuteAsync(agency.OwnerUserId, project.Id))));

        Assert.Contains(deleted, result => result.IsSuccess);
        Assert.Empty(await PhotosAsync(project.Id));
        Assert.Empty(_files.Files);
        Assert.DoesNotContain(await QueuedAsync(), key => key.Contains(project.Id.ToString("N"), StringComparison.Ordinal));
    }

    [PostgreSqlFact]
    public async Task Files_of_a_closed_agency_are_queued_and_those_of_a_deleted_account_returned()
    {
        (Agency closing, OffPlanProject closed) = await AddProjectAsync(published: true);
        string closedFile = (await UploadAsync(closing.OwnerUserId, closed.Id, ReviewBeforePublicationMode.Off)).Value.StorageKey;
        Assert.DoesNotContain(closedFile, await QueuedAsync());
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyClosureStore>().TryCloseAsync(closing.Id, closing.Version)));
        Assert.Empty(await PhotosAsync(closed.Id));
        Assert.Contains(closedFile, await QueuedAsync());

        (Agency erased, OffPlanProject project) = await AddProjectAsync(published: true);
        string file = (await UploadAsync(erased.OwnerUserId, project.Id)).Value.StorageKey;

        // Only a suspended agency goes with the account (ADR-0196).
        await InScopeAsync(async services =>
        {
            IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
            Agency agency = (await agencies.FindByIdAsync(erased.Id))!;
            agency.Suspend("سبب");
            Assert.True(await agencies.TrySaveAsync(agency, agency.Version));
            return true;
        });
        AccountErasure erasure = await InScopeAsync(services => services.GetRequiredService<IAccountErasureStore>().EraseAsync(erased.OwnerUserId));
        Assert.Contains(file, erasure.PhotoStorageKeys);
        Assert.Empty(await PhotosAsync(project.Id));
        Assert.Contains(file, await QueuedAsync());
    }

    [PostgreSqlFact]
    public async Task Photos_that_a_project_of_another_agency_shows_are_found_and_those_of_a_stopped_account_wait()
    {
        // Far from the photos of other tests; the copy differs in 6 bits.
        const long Photo = 0x1B7E_42D8_A5C3_6F09, Copied = Photo ^ 0b11_1111;
        (Agency first, OffPlanProject original) = await AddProjectAsync(published: true);
        (Agency second, OffPlanProject copy) = await AddProjectAsync(published: true);
        (Agency third, OffPlanProject draft) = await AddProjectAsync(published: false);
        var phase = OffPlanProject.Create(Guid.NewGuid(), first.Id, "أبراج 2", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        phase.Publish();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(phase)));
        foreach ((Agency agency, Guid project, long look) in new[] { (first, original.Id, Photo), (first, phase.Id, Photo), (second, copy.Id, Copied), (third, draft.Id, Photo) })
            Assert.Equal(look, (await UploadAsync(agency.OwnerUserId, project, ReviewBeforePublicationMode.Off, fingerprint: look)).Value.Fingerprint);

        // Neither the other project of the same agency nor a draft that nobody has sent in.
        Assert.Equal([new PagePhotoCopy(original.Id, copy.Id, "أبراج — مكتب", true, 1)], await StoreAsync(store => store.ListCopiesAsync([original.Id])));
        Assert.Equal(2, (await StoreAsync(store => store.ListCopiesAsync([copy.Id]))).Count);
        Assert.Empty(await StoreAsync(store => store.ListStoppedAsync([original.Id, copy.Id, draft.Id])));
        Assert.Null((await FindAsync(copy.Id))!.Changes);

        Assert.True((await InScopeAsync(services => services.GetRequiredService<IMarketTransactionRunner>().ExecuteAsync(
            async token => Result.Success(await services.GetRequiredService<IPublishingStopStore>().TryAddAsync(new PublishingStop(first.OwnerUserId, DateTimeOffset.UtcNow, "احتيال"), token))))).Value);
        Assert.Equal(
            new[] { copy.Id, draft.Id }.Order(),
            (await StoreAsync(store => store.ListStoppedAsync([original.Id, phase.Id, copy.Id, draft.Id]))).Select(use => use.PageId).Order());

        // With every setting: the draft waits, and the next such photo of a published project is noted.
        OffPlanProject sent = (await InScopeAsync(services => new PublishOffPlanProjectUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            new ProjectReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>(),
            services.GetRequiredService<IProjectPhotoCopyStore>()).ExecuteAsync(third.OwnerUserId, draft.Id, draft.Version, true))).Value;
        Assert.True(sent.IsAwaitingApproval);
        await UploadAsync(second.OwnerUserId, copy.Id, ReviewBeforePublicationMode.Off, fingerprint: ~Photo);
        Assert.Null((await FindAsync(copy.Id))!.Changes);
        await UploadAsync(second.OwnerUserId, copy.Id, ReviewBeforePublicationMode.Off, fingerprint: Photo);
        Assert.Equal(ProfileChange.Photos, (await FindAsync(copy.Id))!.Changes!.What);

        Task<T> StoreAsync<T>(Func<IProjectPhotoCopyStore, Task<T>> ask) => InScopeAsync(services => ask(services.GetRequiredService<IProjectPhotoCopyStore>()));
    }

    private async Task<(Agency Agency, OffPlanProject Project)> AddProjectAsync(bool published)
    {
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Aleppo", "حلب");
        var project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        if (published)
            project.Publish();
        await InScopeAsync(async services =>
        {
            Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));
            Assert.True(await services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project));
            return true;
        });
        return (agency, (await FindAsync(project.Id))!);
    }

    private Task<Result<ListingPhoto>> UploadAsync(Guid owner, Guid projectId, ReviewBeforePublicationMode mode = ReviewBeforePublicationMode.NewPublishers, Guid? photoId = null, long? fingerprint = null) =>
        InScopeAsync(services => new UploadProjectPhotoUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            services.GetRequiredService<IProjectPhotoRepository>(),
            _files,
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System,
            services.GetRequiredService<IPhotoFileDeletionStore>(),
            Remover(services),
            new ProjectReviewPolicy(mode),
            services.GetRequiredService<IProfileChangeStore>(),
            services.GetRequiredService<IProjectPhotoCopyStore>()).ExecuteAsync(projectId, owner, new MemoryStream(Png), photoId, fingerprint));

    private PhotoFileRemover Remover(IServiceProvider services) => new(services.GetRequiredService<IPhotoFileDeletionStore>(), _files);

    private Task<OffPlanProject?> FindAsync(Guid projectId) =>
        InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().FindByIdAsync(projectId));

    private Task<IReadOnlyList<ListingPhoto>> PhotosAsync(Guid projectId) =>
        InScopeAsync(services => services.GetRequiredService<IProjectPhotoRepository>().ListByListingAsync(projectId));

    private Task<IReadOnlyList<string>> QueuedAsync() =>
        InScopeAsync(services => services.GetRequiredService<IPhotoFileDeletionStore>().ListAsync(DateTimeOffset.UtcNow.AddMinutes(1), null, 1000));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    private sealed class PhotoFiles : IListingPhotoStorage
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
