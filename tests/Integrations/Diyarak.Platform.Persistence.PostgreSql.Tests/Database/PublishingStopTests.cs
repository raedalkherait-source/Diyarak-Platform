using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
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
            Assert.True(await contractors.TryAddAsync(Contractor.Create(contractor, owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944310310", DateTimeOffset.UtcNow)));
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
            return await services.GetRequiredService<IContractorRepository>().TryAddAsync(Contractor.Create(contractor, owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944310310", DateTimeOffset.UtcNow));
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
    public async Task Whoever_has_the_number_of_a_stopped_account_waits_for_moderators()
    {
        Guid stopped = await AddAccountAsync(), back = await AddAccountAsync(), stranger = await AddAccountAsync();
        string digits = $"9{Random.Shared.Next(10_000_000, 99_999_999)}";
        await SetPhoneAsync(stopped, $"+963{digits}");
        await SetPhoneAsync(stranger, "+963911000000");
        int waiting = await CountWaitingAsync();
        Assert.True((await StopAsync(stopped)).IsSuccess);
        // Changed afterwards, which hides nothing.
        await SetPhoneAsync(stopped, "+963911000001");

        IReadOnlyList<MarketListing> drafts = await ImportAsync(back, 3, withoutAgency: true);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(back, drafts[0].Id)).Value);
        Assert.Equal(waiting, await CountWaitingAsync());
        // The number comes only after the first listing, and is typed in another way in the profile.
        Guid contractor = await AddContractorAsync(back, $"0{digits[..3]} {digits[3..6]} {digits[6..]}");
        Assert.Equal(new ReusedNumber(back, EmailOf(back), stopped, EmailOf(stopped)), Assert.Single(await ListReusedAsync(), item => item.StoppedUserId == stopped));
        Assert.Equal(waiting + 1, await CountWaitingAsync());
        await SetPhoneAsync(back, $"+963{digits}");
        Assert.Single(await ListReusedAsync(), item => item.StoppedUserId == stopped);
        Assert.Equal(stopped, Assert.Single((await FindAsync(back)).Value.Account.SameNumber).Stop.UserId);
        Assert.Empty((await FindAsync(stranger)).Value.Account.SameNumber);

        Assert.Equal(ListingStatus.PendingReview, (await PublishAsync(back, drafts[1].Id)).Value);
        Assert.True((await ToggleAsync(back, contractor)).IsAwaitingApproval);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(stranger, (await ImportAsync(stranger, 1, withoutAgency: true))[0].Id)).Value);

        // A new agency waits too, and then its project.
        Guid agent = await AddAccountAsync();
        await SetPhoneAsync(agent, $"+963{digits}");
        Agency agency = (await InScopeAsync(services => new SaveMyAgencyUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IAgencyNameQuery>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            new AgencyReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(agent, new SaveAgencyCommand($"مكتب {digits}", null, "Aleppo", "حلب", null)))).Value;
        Assert.NotNull(agency.ReviewRequestedAt);
        OffPlanProject project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project)));
        Assert.True((await InScopeAsync(services => new PublishOffPlanProjectUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IOffPlanProjectRepository>(),
            new ProjectReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(agent, project.Id, 1, true))).Value.IsAwaitingApproval);

        // Somebody else after all; the other account still waits.
        Assert.True((await ClearAsync(back)).IsSuccess);
        Assert.Equal(PublishingStopErrors.NoStoppedNumber, (await ClearAsync(back)).Error);
        Assert.Equal(ModerationLogAction.PublishingNumberCleared, Assert.Single(await LogAsync(back)).Entry.Action);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(back, drafts[2].Id)).Value);
        Assert.Equal(agent, Assert.Single(await ListReusedAsync(), item => item.StoppedUserId == stopped).UserId);
        AccountDataExport export = await InScopeAsync(services => services.GetRequiredService<IAccountDataExportStore>().ExportAsync(back, DateTimeOffset.UtcNow));
        Assert.Equal(digits, Assert.Single(export.ClearedNumbers!).NumberKey);
        Assert.Equal([digits], (await InScopeAsync(services => services.GetRequiredService<IAccountDataExportStore>().ExportAsync(stopped, DateTimeOffset.UtcNow))).PublishingStop!.NumberKeys);

        // Without a stop, or without the stopped account, the number means nothing.
        Assert.True((await AllowAsync(stopped)).IsSuccess);
        Assert.DoesNotContain(await ListReusedAsync(), item => item.StoppedUserId == stopped);
        // The agency is closed first, as its owner must (ADR-0123).
        await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().MarketAgencies.Where(item => item.OwnerUserId == back).ExecuteDeleteAsync());
        Assert.Equal(AccountErasureStatus.Erased, (await InScopeAsync(services => services.GetRequiredService<IAccountErasureStore>().EraseAsync(back))).Status);
        Assert.False(await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().MarketClearedNumbers.AnyAsync(number => number.UserId == back)));

        Task<int> CountWaitingAsync() => InScopeAsync(services => services.GetRequiredService<IWaitingWorkQuery>().CountAsync());

        Task<IReadOnlyList<ReusedNumber>> ListReusedAsync() => InScopeAsync(services => services.GetRequiredService<IPublishingStopStore>().ListReusedNumbersAsync());

        Task<Result> ClearAsync(Guid user) => InScopeAsync(services => new ClearNumberUseCase(
            services.GetRequiredService<IPublishingStopStore>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            TimeProvider.System).ExecuteAsync(user, Moderator));

        Task<int> SetPhoneAsync(Guid user, string phone) => InScopeAsync(async services =>
        {
            Assert.True((await new SetContactPhoneUseCase(services.GetRequiredService<IContactPhoneRepository>()).ExecuteAsync(user, phone)).IsSuccess);
            return 0;
        });

        Task<Guid> AddContractorAsync(Guid user, string phone) => InScopeAsync(async services =>
        {
            var added = Contractor.Create(Guid.NewGuid(), user, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, phone, DateTimeOffset.UtcNow);
            Assert.True(await services.GetRequiredService<IContractorRepository>().TryAddAsync(added));
            return added.Id;
        });

        Task<Contractor> ToggleAsync(Guid user, Guid contractorId) => InScopeAsync(async services => (await new ToggleContractorPublishUseCase(
            services.GetRequiredService<IContractorRepository>(),
            new ContractorReviewPolicy(ReviewBeforePublicationMode.Off),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(user, contractorId, 1, true)).Value);
    }

    [PostgreSqlFact]
    public async Task Photos_of_a_stopped_account_wait_and_moderators_see_where_else_photos_are()
    {
        // Of this test alone: the database is shared.
        long look = BitConverter.ToInt64(Guid.NewGuid().ToByteArray());
        Guid first = await AddAccountAsync();
        Guid second = await AddAccountAsync();
        Guid original = (await ImportAsync(first, 1, withoutAgency: true))[0].Id;
        IReadOnlyList<MarketListing> later = await ImportAsync(second, 3, withoutAgency: true);
        (Guid copy, Guid different, Guid plain) = (later[0].Id, later[1].Id, later[2].Id);
        await AddPhotoAsync(original, look);
        await AddPhotoAsync(original, ~look, 1);
        await AddPhotoAsync(copy, look ^ 0b111111);
        await AddPhotoAsync(different, look ^ 0b1111111);
        await AddPhotoAsync(plain, null);

        // Drafts are nobody's business, and an owner may show a photo twice.
        Assert.Empty(await CopiesAsync(copy));
        Assert.Equal(ListingStatus.Published, (await PublishAsync(first, original)).Value);
        PhotoCopy found = Assert.Single(await CopiesAsync(copy));
        Assert.Equal((original, ListingStatus.Published, first, false, 1), (found.ListingId, found.Status, found.PublisherUserId, found.PublisherStopped, found.Photos));
        Assert.Empty(await CopiesAsync(different));
        Assert.Empty(await CopiesAsync(plain));
        Assert.Empty(await StoppedPhotosAsync(copy, different, plain));

        // What the account had when it was stopped counts, also after it has deleted the photo.
        Assert.True((await StopAsync(first)).IsSuccess);
        await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().MarketListingPhotos.Where(photo => photo.ListingId == original).ExecuteDeleteAsync());
        StoppedPhotoUse use = Assert.Single(await StoppedPhotosAsync(original, copy, different, plain));
        Assert.Equal((copy, first, EmailOf(first)), (use.ListingId, use.StoppedUserId, use.StoppedEmail));
        Assert.Equal(ListingStatus.PendingReview, (await PublishAsync(second, copy)).Value);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(second, different)).Value);

        Assert.True((await AllowAsync(first)).IsSuccess);
        Assert.Empty(await StoppedPhotosAsync(copy));
    }

    [PostgreSqlFact]
    public async Task Photos_of_a_listing_that_was_taken_down_wait_and_other_repetitions_are_only_told()
    {
        // Of this test alone: the database is shared.
        long look = BitConverter.ToInt64(Guid.NewGuid().ToByteArray());
        Guid owner = await AddAccountAsync();
        Guid other = await AddAccountAsync();
        IReadOnlyList<MarketListing> listings = await ImportAsync(owner, 5, withoutAgency: true);
        (Guid first, Guid again, Guid third, Guid plain, Guid last) = (listings[0].Id, listings[1].Id, listings[2].Id, listings[3].Id, listings[4].Id);
        Guid foreign = (await ImportAsync(other, 1, withoutAgency: true))[0].Id;
        foreach (Guid listing in new[] { first, again, third, foreign })
            await AddPhotoAsync(listing, look);
        await AddPhotoAsync(plain, ~look);

        // A draft is not shown to anybody yet.
        Assert.Empty(await OwnAsync(again));
        Assert.Equal(ListingStatus.Published, (await PublishAsync(owner, first)).Value);
        OwnPhotoCopy shown = Assert.Single(await OwnAsync(again, plain, foreign));
        Assert.Equal((again, first, ListingStatus.Published, false, 1), (shown.ListingId, shown.OtherId, shown.Status, shown.TakenDown, shown.Photos));

        Assert.Empty(await InScopeAsync(services => services.GetRequiredService<IPhotoCopyStore>().ListOwnAsync([again], onlyTakenDown: true)));

        // The same home for rent is another offer.
        await SetIntentAsync(again, TransactionIntent.Rent);
        Assert.Empty(await OwnAsync(again));
        Assert.Equal(ListingStatus.Published, (await PublishAsync(owner, again)).Value);

        // Once moderators have taken it down, every offer with these photos waits, also when the owner withdraws the listing.
        Assert.True((await ModerateAsync(first, ModerationAction.Suspend)).IsSuccess);
        Assert.True(Assert.Single(await OwnAsync(third), copy => copy.OtherId == first).TakenDown);
        await CloseAsync(first);
        OwnPhotoCopy withdrawn = Assert.Single(await OwnAsync(third), copy => copy.OtherId == first);
        Assert.Equal((ListingStatus.Closed, true), (withdrawn.Status, withdrawn.TakenDown));
        Assert.Equal(ListingStatus.PendingReview, (await PublishAsync(owner, third)).Value);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(owner, plain)).Value);
        Assert.Equal(ListingStatus.Published, (await PublishAsync(other, foreign)).Value);

        // One that came back and was ended by its owner later is no reason.
        Assert.True((await ModerateAsync(plain, ModerationAction.Suspend)).IsSuccess);
        Assert.True((await ModerateAsync(plain, ModerationAction.Reinstate)).IsSuccess);
        await CloseAsync(plain);
        await AddPhotoAsync(last, ~look);
        Assert.Empty(await OwnAsync(last));
        Assert.Equal(ListingStatus.Published, (await PublishAsync(owner, last)).Value);

        Task SetIntentAsync(Guid listing, TransactionIntent intent) => InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().Database
            .ExecuteSqlAsync($"UPDATE market.listings SET transaction_intent = {(int)intent} WHERE id = {listing}"));

        async Task CloseAsync(Guid listing) => Assert.True((await InScopeAsync(services => new ChangeListingStatusUseCase(
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(listing, owner, ListingStatusChange.Close, ListingClosureReason.Withdrawn))).IsSuccess);
    }

    [PostgreSqlFact]
    public async Task A_mistaken_stop_gives_back_what_it_took_and_nothing_that_changed()
    {
        Guid owner = await AddAccountAsync();
        IReadOnlyList<MarketListing> listings = await ImportAsync(owner, 9, withoutAgency: true);
        Guid[] ids = [.. listings.Select(listing => listing.Id)];
        (Guid shown, Guid paused, Guid earlier, Guid edited, Guid moved, Guid photographed, Guid looked, Guid asked, Guid draft) =
            (ids[0], ids[1], ids[2], ids[3], ids[4], ids[5], ids[6], ids[7], ids[8]);
        // More than an account publishes without a package.
        Guid agency = (await FindAsync(owner)).Value.Account.Agency!.Id;
        Assert.True((await InScopeAsync(services => new AssignAgencyPackageUseCase(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IAgencyPackageRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            services.GetRequiredService<IOwnerNoticeOutbox>(),
            TimeProvider.System).ExecuteAsync(agency, Moderator, 50, 30, null))).IsSuccess);
        foreach (Guid id in ids.Where(id => id != draft))
            Assert.Equal(ListingStatus.Published, (await PublishAsync(owner, id)).Value);
        Assert.True((await ChangeAsync(owner, paused, ListingStatusChange.Pause)).IsSuccess);
        Assert.True((await ModerateAsync(earlier, ModerationAction.Suspend)).IsSuccess);

        Assert.True((await StopAsync(owner)).IsSuccess);
        Assert.Equal(7, (await FindAsync(owner)).Value.Account.Restorable);

        await ExecuteAsync($"UPDATE market.listings SET price_amount = 1, version = version + 1 WHERE id = {edited}");
        await ExecuteAsync($"UPDATE market.properties SET street = 'شارع آخر' WHERE id = (SELECT subject_id FROM market.listings WHERE id = {moved})");
        await AddPhotoAsync(photographed, null);
        Assert.True((await ModerateAsync(looked, ModerationAction.KeepSuspended)).IsSuccess);
        Assert.True((await InScopeAsync(services => new RequestListingReviewUseCase(
            services.GetRequiredService<IMarketListingRepository>(), services.GetRequiredService<IMarketTransactionRunner>(), TimeProvider.System).ExecuteAsync(asked, owner))).IsSuccess);
        Assert.Equal(3, (await FindAsync(owner)).Value.Account.Restorable);

        Assert.True((await AllowAsync(owner, restore: true)).IsSuccess);

        Dictionary<Guid, ListingStatus> now = (await ListingsAsync(owner)).ToDictionary(listing => listing.Id, listing => listing.Status);
        Assert.Equal((ListingStatus.Published, ListingStatus.Paused, ListingStatus.Published, ListingStatus.Draft), (now[shown], now[paused], now[asked], now[draft]));
        Assert.All(new[] { earlier, edited, moved, photographed, looked }, id => Assert.Equal(ListingStatus.Suspended, now[id]));
        Assert.Equal((ModerationLogAction.PublishingAllowed, "restoredListings=3"), ((await LogAsync(owner))[0].Entry.Action, (await LogAsync(owner))[0].Entry.Details));
        Assert.Equal(0, (await FindAsync(owner)).Value.Account.Restorable);

        // The next stop starts anew, also for what came back.
        Assert.True((await StopAsync(owner)).IsSuccess);
        Assert.Equal(3, (await FindAsync(owner)).Value.Account.Restorable);

        Task ExecuteAsync(FormattableString statement) =>
            InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().Database.ExecuteSqlAsync(statement));
    }

    [PostgreSqlFact]
    public async Task Reviews_of_a_stopped_account_are_neither_shown_nor_counted_until_it_is_allowed_again()
    {
        Guid author = await AddAccountAsync();
        Guid owner = await AddAccountAsync();
        string word = owner.ToString("N");
        var contractor = Contractor.Create(Guid.NewGuid(), owner, $"دهان {word}", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944310322", DateTimeOffset.UtcNow);
        contractor.Publish();
        Agency agency = Agency.Create(Guid.NewGuid(), owner, $"مكتب {word}", null, "Aleppo", "حلب");
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TryAddAsync(contractor)));
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency)));
        // The directory lists an agency with something published.
        Assert.True((await PublishAsync(owner, (await ImportAsync(owner, 1))[0].Id)).IsSuccess);
        foreach ((Guid subject, ReviewSubjectType type) in new[] { (contractor.Id, ReviewSubjectType.Contractor), (agency.Id, ReviewSubjectType.Agency) })
        {
            await AddAsync(author, subject, type, 1);
            await AddAsync(Guid.NewGuid(), subject, type, 5);
        }

        await AssertSeenAsync(2, 3);
        PublisherAccount account = (await FindAsync(author)).Value.Account;
        Assert.Equal(2, account.Reviews);
        // The newest first, with what each is about (ADR-0323).
        Assert.Equal([(agency.Id, agency.Name, false), (contractor.Id, contractor.Name, false)],
            account.LatestReviews.Select(item => (item.Review.SubjectId, item.SubjectName, item.AuthorIsStopped)));
        Assert.True((await StopAsync(author)).IsSuccess);
        Assert.All((await FindAsync(author)).Value.Account.LatestReviews, item => Assert.True(item.AuthorIsStopped));
        ReviewReport report = new(Guid.NewGuid(), account.LatestReviews[0].Review.Id, ReviewReportReason.Fake, null, DateTimeOffset.UtcNow);
        await InScopeAsync(async services =>
        {
            await services.GetRequiredService<IReviewReportRepository>().AddAsync(report);
            return true;
        });
        Assert.True((await InScopeAsync(services => services.GetRequiredService<IReviewReportRepository>().ListReportedAsync(0, 1000))).Items
            .Single(item => item.Review.Review.Id == report.ReviewId).Review.AuthorIsStopped);
        await AssertSeenAsync(1, 5);
        // Its author still has it in the copy of their data.
        Assert.Equal(2, (await InScopeAsync(services => services.GetRequiredService<IAccountDataExportStore>().ExportAsync(author, DateTimeOffset.UtcNow))).Reviews.Count);
        Assert.True((await AllowAsync(author)).IsSuccess);
        await AssertSeenAsync(2, 3);

        async Task AssertSeenAsync(int count, double average)
        {
            foreach (Guid subject in new[] { contractor.Id, agency.Id })
            {
                Assert.Equal(count, (await InScopeAsync(services => services.GetRequiredService<IReviewRepository>().ListBySubjectAsync(subject, 0, 10))).Count);
                Assert.Equal((average, count), await InScopeAsync(services => services.GetRequiredService<IReviewRepository>().GetSubjectAverageAsync(subject)));
            }

            ContractorWithRating listed = Assert.Single((await InScopeAsync(services => services.GetRequiredService<IContractorDirectoryQuery>().ListAsync(null, null, [word], 0, 5))).Items);
            Assert.Equal((average, count), (listed.AverageRating, listed.ReviewCount));
            AgencyInDirectory office = Assert.Single((await InScopeAsync(services => services.GetRequiredService<IAgencyDirectoryQuery>().ListAsync(null, [word], 0, 5))).Items);
            Assert.Equal((average, count), (office.AverageRating, office.ReviewCount));
            Assert.Equal(2 * count, (await InScopeAsync(services => services.GetRequiredService<IReviewNewsQuery>().ListAsync(owner, DateTimeOffset.UtcNow.AddDays(-1), 10))).Received.Count);
        }

        async Task AddAsync(Guid by, Guid subject, ReviewSubjectType type, int rating) =>
            Assert.True(await InScopeAsync(services => services.GetRequiredService<IReviewRepository>()
                .TryAddAsync(Review.Create(Guid.NewGuid(), by, subject, type, rating, null, DateTimeOffset.UtcNow))));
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
    public async Task Photos_of_work_that_another_contractor_shows_are_found_and_those_of_a_stopped_account_wait()
    {
        // Far from the photos of other tests; the copy differs in 6 bits and the other photo in 32.
        const long Work = 0x3A5C_96E1_0F2D_B487, Copied = Work ^ 0b11_1111, Other = Work ^ 0xFFFF_FFFF;
        Guid first = await AddAccountAsync(), second = await AddAccountAsync(), third = await AddAccountAsync();
        Guid original = await AddContractorAsync(first), copy = await AddContractorAsync(second), draft = await AddContractorAsync(third);
        ListingPhoto photo = await UploadAsync(first, original, Work);
        await UploadAsync(first, original, null);
        Assert.Equal(Work, photo.Fingerprint);
        Assert.Equal(Work, (await InScopeAsync(services => services.GetRequiredService<IContractorPhotoRepository>().FindAsync(original, photo.Id)))!.Fingerprint);
        await UploadAsync(second, copy, Copied);
        await UploadAsync(second, copy, Other);
        await UploadAsync(third, draft, Work);

        // Nobody has sent the others in yet.
        Assert.Empty(await CopiesOfAsync(original));
        Assert.True((await ToggleAsync(first, original)).IsPublished);
        Assert.True((await ToggleAsync(second, copy)).IsPublished);
        Assert.Equal([new ContractorPhotoCopy(original, copy, "مقاول", true, 1)], await CopiesOfAsync(original));
        Assert.Equal([(copy, original), (original, copy)], (await CopiesOfAsync(copy, original)).Select(found => (found.ContractorId, found.OtherId)).OrderBy(pair => pair.ContractorId == original));
        Assert.Empty(await StoppedOfAsync(original, copy, draft));

        // The photos are remembered with the stop, also when they are deleted afterwards.
        Assert.True((await StopAsync(first)).IsSuccess);
        await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().Database.ExecuteSqlAsync($"DELETE FROM market.contractor_photos WHERE contractor_id = {original}"));
        Assert.Equal(new[] { copy, draft }.Order(), (await StoppedOfAsync(original, copy, draft)).Select(use => use.ContractorId).Order());
        Assert.All(await StoppedOfAsync(copy, draft), use => Assert.Equal((first, EmailOf(first)), (use.StoppedUserId, use.StoppedEmail)));
        Assert.True((await ToggleAsync(third, draft)).IsAwaitingApproval);

        // One that is published already stays, and moderators hear of the next such photo with every setting.
        Assert.Null((await ContractorAsync(copy)).Changes);
        await UploadAsync(second, copy, Other);
        Assert.Null((await ContractorAsync(copy)).Changes);
        await UploadAsync(second, copy, Copied);
        Assert.Equal((true, ProfileChange.Photos), ((await ContractorAsync(copy)).IsPublished, (await ContractorAsync(copy)).Changes!.What));

        // The same photos in a listing are found as well.
        Guid listing = (await ImportAsync(second, 1, withoutAgency: true))[0].Id;
        await AddPhotoAsync(listing, Work);
        Assert.Equal(first, Assert.Single(await StoppedPhotosAsync(listing)).StoppedUserId);

        Assert.True((await AllowAsync(first)).IsSuccess);
        Assert.Empty(await StoppedOfAsync(copy, draft));

        async Task<Guid> AddContractorAsync(Guid owner)
        {
            var contractor = Contractor.Create(Guid.NewGuid(), owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, $"+96394{Random.Shared.Next(1_000_000, 9_999_999)}", DateTimeOffset.UtcNow);
            Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TryAddAsync(contractor)));
            return contractor.Id;
        }

        async Task<ListingPhoto> UploadAsync(Guid owner, Guid contractor, long? fingerprint)
        {
            var files = new ContractorPhotoTests.PhotoFiles();
            return (await InScopeAsync(services => new UploadContractorPhotoUseCase(
                services.GetRequiredService<IContractorRepository>(),
                services.GetRequiredService<IContractorPhotoRepository>(),
                files,
                services.GetRequiredService<IMarketTransactionRunner>(),
                TimeProvider.System,
                services.GetRequiredService<IPhotoFileDeletionStore>(),
                new PhotoFileRemover(services.GetRequiredService<IPhotoFileDeletionStore>(), files),
                new ContractorReviewPolicy(ReviewBeforePublicationMode.Off),
                services.GetRequiredService<IProfileChangeStore>(),
                services.GetRequiredService<IContractorPhotoCopyStore>()).ExecuteAsync(contractor, owner, new MemoryStream(ContractorPhotoTests.Png), fingerprint: fingerprint))).Value;
        }

        async Task<Contractor> ToggleAsync(Guid owner, Guid contractor) => (await InScopeAsync(async services => await new ToggleContractorPublishUseCase(
            services.GetRequiredService<IContractorRepository>(), new ContractorReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>(), services.GetRequiredService<IContractorPhotoCopyStore>())
            .ExecuteAsync(owner, contractor, (await ContractorAsync(contractor)).Version, true))).Value;

        async Task<Contractor> ContractorAsync(Guid contractor) =>
            (await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().FindByIdAsync(contractor)))!;

        Task<IReadOnlyList<ContractorPhotoCopy>> CopiesOfAsync(params Guid[] contractors) =>
            InScopeAsync(services => services.GetRequiredService<IContractorPhotoCopyStore>().ListCopiesAsync(contractors));

        Task<IReadOnlyList<StoppedContractorPhoto>> StoppedOfAsync(params Guid[] contractors) =>
            InScopeAsync(services => services.GetRequiredService<IContractorPhotoCopyStore>().ListStoppedAsync(contractors));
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

    private Task<IReadOnlyList<PhotoCopy>> CopiesAsync(Guid listing) =>
        InScopeAsync(services => services.GetRequiredService<IPhotoCopyStore>().ListCopiesAsync(listing, 10));

    private Task<IReadOnlyList<OwnPhotoCopy>> OwnAsync(params Guid[] listings) =>
        InScopeAsync(services => services.GetRequiredService<IPhotoCopyStore>().ListOwnAsync(listings));

    private Task<IReadOnlyList<StoppedPhotoUse>> StoppedPhotosAsync(params Guid[] listings) =>
        InScopeAsync(services => services.GetRequiredService<IPhotoCopyStore>().ListStoppedAsync(listings));

    private async Task AddPhotoAsync(Guid listing, long? fingerprint, int position = 0)
    {
        var photo = new ListingPhoto(Guid.NewGuid(), listing, $"listings/{Guid.NewGuid():N}.jpg", ListingPhotoFormat.Jpeg, 1, position, DateTimeOffset.UtcNow, fingerprint);
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IListingPhotoRepository>().TryAddAsync(photo)));
        Assert.Equal(fingerprint, (await InScopeAsync(services => services.GetRequiredService<IListingPhotoRepository>().FindAsync(listing, photo.Id)))!.Fingerprint);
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
            reviewPolicy: new ReviewBeforePublicationPolicy(mode, services.GetRequiredService<IPublicationHistory>(), services.GetRequiredService<IPublishingStopStore>(), services.GetRequiredService<IPhotoCopyStore>()),
            stops: services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(listing, owner));

    private Task<Result<long>> ChangeAsync(Guid owner, Guid listing, ListingStatusChange change) =>
        InScopeAsync(services => new ChangeListingStatusUseCase(
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System,
            services.GetRequiredService<IPublishingStopStore>()).ExecuteAsync(listing, owner, change));

    private Task<Result<PublisherForModerators>> FindAsync(Guid owner) => InScopeAsync(services => Publishers(services).ExecuteAsync(owner));

    private Task<Result> StopAsync(Guid owner, string reason = Reason) => InScopeAsync(services => Stop(services).ExecuteAsync(owner, Moderator, reason));

    private Task<Result> AllowAsync(Guid owner, bool restore = false) => InScopeAsync(services => new AllowPublishingUseCase(
        services.GetRequiredService<IPublishingStopStore>(),
        Listings(services),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System).ExecuteAsync(owner, Moderator, restore));

    private Task<Result> ModerateAsync(Guid listing, ModerationAction action = ModerationAction.Reinstate) =>
        InScopeAsync(services => Listings(services).ExecuteAsync(listing, Moderator, action, Reason));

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
