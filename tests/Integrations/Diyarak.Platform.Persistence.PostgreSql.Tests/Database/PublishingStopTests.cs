using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Moderators stop an account from publishing (ADR-0310).</summary>
[Collection(DatabaseTests.Name)]
public sealed class PublishingStopTests(PostgreSqlDatabase database)
{
    private const string Reason = "إعلانات احتيالية";
    private static readonly Guid Moderator = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task A_stopped_account_shows_nothing_and_publishes_nothing_until_it_is_allowed_again()
    {
        Guid owner = await AddAccountAsync();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>()
            .TryAddAsync(Agency.Create(Guid.NewGuid(), owner, "مكتب الموقوف", null, "Aleppo", "حلب"))));
        IReadOnlyList<MarketListing> drafts = await ImportAsync(owner, 5);
        foreach (MarketListing draft in drafts.Take(3))
            Assert.True((await PublishAsync(owner, draft.Id)).IsSuccess);
        Assert.True((await ChangeAsync(owner, drafts[1].Id, ListingStatusChange.Pause)).IsSuccess);
        Assert.Equal(ListingStatus.PendingReview, (await PublishAsync(owner, drafts[3].Id, ReviewBeforePublicationMode.All)).Value);
        Guid contractor = Guid.NewGuid();
        await InScopeAsync(async services =>
        {
            IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
            Assert.True(await contractors.TryAddAsync(Contractor.Create(contractor, owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", DateTimeOffset.UtcNow)));
            return (await new ToggleContractorPublishUseCase(contractors, new ContractorReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System).ExecuteAsync(owner, contractor, 1, true)).IsSuccess;
        });

        PublisherAccount before = (await FindAsync(owner)).Value.Account;
        Assert.Equal((2, 1, 1, 1), (before.ListingCounts[ListingStatus.Published], before.ListingCounts[ListingStatus.Paused], before.ListingCounts[ListingStatus.PendingReview], before.ListingCounts[ListingStatus.Draft]));
        Assert.Equal((5, true, true, null), (before.Listings.Count, before.Agency!.IsVisible, before.Contractor!.IsVisible, before.Stop));

        Assert.True((await StopAsync(owner)).IsSuccess);
        Assert.Equal(PublishingStopErrors.AlreadyStopped, (await StopAsync(owner)).Error);

        PublisherAccount stopped = (await FindAsync(owner)).Value.Account;
        Assert.Equal((3, 2), (stopped.ListingCounts[ListingStatus.Suspended], stopped.ListingCounts[ListingStatus.Draft]));
        Assert.Equal((true, true, Reason), (stopped.Agency!.IsSuspended, stopped.Contractor!.IsSuspended, stopped.Stop!.Reason));
        Assert.Contains(await InScopeAsync(services => services.GetRequiredService<IPublishingStopStore>().ListAsync()), item => item.Stop.UserId == owner && item.Email == EmailOf(owner));
        Assert.All(await ListingsAsync(owner), listing => Assert.True(listing.ModerationNote == Reason || listing.Id == drafts[4].Id));

        // One message for everything.
        Guid[] subjects = [owner, before.Agency.Id, contractor, .. drafts.Select(draft => draft.Id)];
        Assert.Equal([(owner, OwnerNoticeKind.PublishingStopped)], await WaitingAsync(subjects));
        Assert.Equal("listings=4", (await LogAsync(owner))[0].Entry.Details);
        Assert.Equal(Reason, (await InScopeAsync(services => services.GetRequiredService<IAccountDataExportStore>().ExportAsync(owner, DateTimeOffset.UtcNow))).PublishingStop!.Reason);

        // Neither the owner nor a moderator who does not know of it shows anything.
        Assert.Equal(PublishingStopErrors.Stopped, (await PublishAsync(owner, drafts[4].Id)).Error);
        Assert.Equal(PublishingStopErrors.OwnerStopped, (await ModerateAsync(drafts[0].Id)).Error);
        Assert.Equal(PublishingStopErrors.OwnerStopped, (await InScopeAsync(services => Agencies(services).ExecuteAsync(before.Agency.Id, Moderator, AgencyModerationAction.Reinstate))).Error);
        Assert.Equal(PublishingStopErrors.OwnerStopped, (await InScopeAsync(services => Contractors(services).ExecuteAsync(contractor, Moderator, ContractorModerationAction.Reinstate))).Error);

        Assert.True((await AllowAsync(owner)).IsSuccess);
        Assert.Equal(PublishingStopErrors.NotStopped, (await AllowAsync(owner)).Error);
        // The owner had not been told yet, so there is nothing to tell.
        Assert.Empty(await WaitingAsync(subjects));
        Assert.Equal([ModerationLogAction.PublishingAllowed, ModerationLogAction.PublishingStopped], (await LogAsync(owner)).Select(item => item.Entry.Action));
        Assert.Equal(3, (await FindAsync(owner)).Value.Account.ListingCounts[ListingStatus.Suspended]);
        Assert.True((await ModerateAsync(drafts[0].Id)).IsSuccess);
        Assert.True((await PublishAsync(owner, drafts[4].Id)).IsSuccess);

        // A deleted account leaves no stop behind, and no message.
        Assert.True((await StopAsync(owner)).IsSuccess);
        Assert.Equal(AccountErasureStatus.Erased, (await InScopeAsync(services => services.GetRequiredService<IAccountErasureStore>().EraseAsync(owner))).Status);
        Assert.Null(await InScopeAsync(services => services.GetRequiredService<IPublishingStopStore>().FindAsync(owner)));
        Assert.Empty(await WaitingAsync(subjects));
        Assert.Equal(PublishingStopErrors.AccountNotFound, (await StopAsync(owner)).Error);
    }

    [PostgreSqlFact]
    public async Task A_stopped_account_opens_no_agency_and_publishes_no_project_or_profile()
    {
        Guid owner = await AddAccountAsync(), other = await AddAccountAsync();
        var agency = Agency.Create(Guid.NewGuid(), owner, "مكتب المشاريع", null, "Aleppo", "حلب");
        OffPlanProject project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        Guid contractor = Guid.NewGuid();
        await InScopeAsync(async services =>
        {
            Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));
            Assert.True(await services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project));
            return await services.GetRequiredService<IContractorRepository>().TryAddAsync(Contractor.Create(contractor, owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", DateTimeOffset.UtcNow));
        });
        // Stops alone, as an agency that is down would answer first.
        foreach (Guid user in new[] { owner, other })
            Assert.True((await InScopeAsync(services => services.GetRequiredService<IMarketTransactionRunner>().ExecuteAsync(async token =>
                await services.GetRequiredService<IPublishingStopStore>().TryAddAsync(new PublishingStop(user, DateTimeOffset.UtcNow, Reason), token)
                    ? Result.Success()
                    : Result.Failure(PublishingStopErrors.AlreadyStopped)))).IsSuccess);

        Assert.Equal(PublishingStopErrors.Stopped, (await InScopeAsync(services => new SaveMyAgencyUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IAgencyNameQuery>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            new AgencyReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(other, new SaveAgencyCommand("مكتب آخر", null, "Aleppo", "حلب", null)))).Error);
        Assert.Equal(PublishingStopErrors.Stopped, (await InScopeAsync(services => new PublishOffPlanProjectUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            new ProjectReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(owner, project.Id, 1, true))).Error);
        Assert.Equal(PublishingStopErrors.Stopped, (await InScopeAsync(services => new ToggleContractorPublishUseCase(
            services.GetRequiredService<IContractorRepository>(),
            new ContractorReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(owner, contractor, 1, true))).Error);
    }

    [PostgreSqlFact]
    public async Task A_moderator_is_not_stopped()
    {
        Guid moderator = await AddAccountAsync();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IModeratorRepository>().TryAddAsync(new Moderator(moderator, DateTimeOffset.UtcNow, Moderator))));

        Assert.Equal(PublishingStopErrors.Moderator, (await StopAsync(moderator)).Error);
        Assert.Equal(PublishingStopErrors.InvalidRequest, (await StopAsync(moderator, " ")).Error);
    }

    [PostgreSqlFact]
    public async Task Nothing_is_published_at_the_moment_of_the_stop()
    {
        for (int round = 0; round < 5; round++)
        {
            Guid owner = await AddAccountAsync();
            IReadOnlyList<MarketListing> drafts = await ImportAsync(owner, 5, withoutAgency: true);

            Task<Result<ListingStatus>[]> publishing = Task.WhenAll(drafts.Select(draft => PublishAsync(owner, draft.Id)));
            Result stopped = await StopAsync(owner);
            await publishing;

            Assert.True(stopped.IsSuccess);
            Assert.DoesNotContain(await ListingsAsync(owner), listing => listing.Status == ListingStatus.Published);
        }
    }

    [PostgreSqlFact]
    public async Task A_stop_that_fails_halfway_changes_nothing()
    {
        Guid owner = await AddAccountAsync();
        IReadOnlyList<MarketListing> drafts = await ImportAsync(owner, 2, withoutAgency: true);
        foreach (MarketListing draft in drafts)
            Assert.True((await PublishAsync(owner, draft.Id)).IsSuccess);

        await Assert.ThrowsAsync<InvalidOperationException>(() => InScopeAsync(services => Stop(services, new FailingNotices()).ExecuteAsync(owner, Moderator, Reason)));

        Assert.All(await ListingsAsync(owner), listing => Assert.Equal(ListingStatus.Published, listing.Status));
        Assert.Null((await FindAsync(owner)).Value.Account.Stop);
        Assert.Empty(await LogAsync(owner));
    }

    private static string EmailOf(Guid user) => $"u{user:N}@example.test";

    private async Task<Guid> AddAccountAsync()
    {
        var user = Guid.NewGuid();
        await InScopeAsync(services =>
        {
            PlatformDbContext db = services.GetRequiredService<PlatformDbContext>();
            db.EmailAccounts.Add(new EmailAccountRecord { Email = EmailOf(user), UserId = user, CreatedAt = DateTimeOffset.UtcNow });
            return db.SaveChangesAsync();
        });
        return user;
    }

    private async Task<IReadOnlyList<MarketListing>> ImportAsync(Guid owner, int count, bool withoutAgency = false)
    {
        // Only agencies import; the rest of the test needs none.
        if (withoutAgency)
        {
            Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>()
                .TryAddAsync(Agency.Create(Guid.NewGuid(), owner, "مكتب", null, "Aleppo", "حلب"))));
        }

        Assert.True((await InScopeAsync(services => new BulkImportListingsUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IMarketPropertyRepository>(),
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IImportedListingQuery>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System).ExecuteAsync(
                owner,
                [.. Enumerable.Range(1, count).Select(i => new BulkImportRow("Apartment", "حلب", "Aleppo", null, $"شقة رقم {i}", "Owner", "Sell", 50_000m + i, "USD", false, true, false))]))).IsSuccess);
        return await ListingsAsync(owner);
    }

    private Task<IReadOnlyList<MarketListing>> ListingsAsync(Guid owner) =>
        InScopeAsync(services => services.GetRequiredService<IMarketListingRepository>().FindByPublisherUserIdAsync(owner));

    private Task<Result<ListingStatus>> PublishAsync(Guid owner, Guid listing, ReviewBeforePublicationMode mode = ReviewBeforePublicationMode.Off) =>
        InScopeAsync(services => new PublishListingUseCase(
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IPropertyExistenceChecker>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IActiveListingCounter>(),
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IAgencyPackageRepository>(),
            reviewPolicy: new ReviewBeforePublicationPolicy(mode, services.GetRequiredService<IPublicationHistory>()),
            stops: services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(listing, owner));

    private Task<Result<long>> ChangeAsync(Guid owner, Guid listing, ListingStatusChange change) =>
        InScopeAsync(services => new ChangeListingStatusUseCase(
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(listing, owner, change));

    private Task<Result<PublisherForModerators>> FindAsync(Guid owner) => InScopeAsync(services => Publishers(services).ExecuteAsync(owner));

    private Task<Result> StopAsync(Guid owner, string reason = Reason) => InScopeAsync(services => Stop(services).ExecuteAsync(owner, Moderator, reason));

    private Task<Result> AllowAsync(Guid owner) => InScopeAsync(services => new AllowPublishingUseCase(
        services.GetRequiredService<IPublishingStopStore>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System).ExecuteAsync(owner, Moderator));

    private Task<Result> ModerateAsync(Guid listing) =>
        InScopeAsync(services => Listings(services).ExecuteAsync(listing, Moderator, ModerationAction.Reinstate));

    private Task<IReadOnlyList<ModerationLogItem>> LogAsync(Guid owner) =>
        InScopeAsync(services => services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Account, owner, 10));

    private async Task<(Guid, OwnerNoticeKind)[]> WaitingAsync(Guid[] subjects) =>
        [.. (await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().MarketOwnerNotices.AsNoTracking()
            .Where(notice => notice.ProcessedAt == null && subjects.Contains(notice.SubjectId)).ToListAsync()))
            .Select(notice => (notice.SubjectId, (OwnerNoticeKind)notice.Kind))];

    private static GetPublisherForModeratorsUseCase Publishers(IServiceProvider services) =>
        new(services.GetRequiredService<IPublishingStopStore>(), services.GetRequiredService<IModeratorRepository>(), new NobodyConfigured());

    private static StopPublishingUseCase Stop(IServiceProvider services, IOwnerNoticeOutbox? notices = null) => new(
        services.GetRequiredService<IPublishingStopStore>(),
        Publishers(services),
        Listings(services),
        Agencies(services),
        Contractors(services),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        notices ?? services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System);

    private static ModerateListingUseCase Listings(IServiceProvider services) => new(
        services.GetRequiredService<IMarketListingRepository>(),
        services.GetRequiredService<IListingReportRepository>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System,
        services.GetRequiredService<IListingChangeStore>(),
        services.GetRequiredService<IListingPromotionStore>(),
        services.GetRequiredService<IPublishingStopStore>());

    private static ModerateAgencyUseCase Agencies(IServiceProvider services) => new(
        services.GetRequiredService<IAgencyRepository>(),
        services.GetRequiredService<IAgencyReportRepository>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System,
        services.GetRequiredService<IPublishingStopStore>());

    private static ModerateContractorUseCase Contractors(IServiceProvider services) => new(
        services.GetRequiredService<IContractorRepository>(),
        services.GetRequiredService<IContractorReportRepository>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System,
        services.GetRequiredService<IPublishingStopStore>());

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    private sealed class NobodyConfigured : IConfiguredModerators
    {
        public IReadOnlyList<string> Emails => [];

        public bool Contains(EmailAddress email) => false;
    }

    private sealed class FailingNotices : IOwnerNoticeOutbox
    {
        public Task RecordAsync(Guid subjectId, OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The notice cannot be written.");

        public Task<int> ExpireAsync(DateTimeOffset recordedBefore, DateTimeOffset processedAt, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<IReadOnlyList<OwnerNotice>> ListWaitingAsync(int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OwnerNotice>>([]);

        public Task<bool> TryCompleteAsync(OwnerNotice notice, OwnerNoticeOutcome outcome, DateTimeOffset processedAt, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task SetOutcomeAsync(Guid noticeId, OwnerNoticeOutcome outcome, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
