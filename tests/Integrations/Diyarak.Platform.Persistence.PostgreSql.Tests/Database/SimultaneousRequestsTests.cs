using System.Collections.Concurrent;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Limits that count before adding, with requests at the same moment (ADR-0133).</summary>
[Collection(DatabaseTests.Name)]
public sealed class SimultaneousRequestsTests(PostgreSqlDatabase database)
{
    private const int Requests = 12;

    [PostgreSqlFact]
    public async Task Publishing_does_not_pass_the_quota()
    {
        Guid agent = await AddAgencyAsync();
        await InScopeAsync(services => Import(services).ExecuteAsync(agent, Rows(Requests)));
        IReadOnlyList<MarketListing> drafts = await ListingsAsync(agent);

        Result<ListingStatus>[] results = await Task.WhenAll(drafts.Select(draft => InScopeAsync(services =>
            new PublishListingUseCase(
                services.GetRequiredService<IMarketListingRepository>(),
                services.GetRequiredService<IPropertyExistenceChecker>(),
                services.GetRequiredService<IMarketTransactionRunner>(),
                services.GetRequiredService<IActiveListingCounter>(),
                services.GetRequiredService<IAgencyRepository>(),
                services.GetRequiredService<IAgencyPackageRepository>()).ExecuteAsync(draft.Id, agent))));

        Assert.Equal(AgencyPackage.DefaultFreeQuota, results.Count(result => result.IsSuccess));
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(PublishListingErrors.QuotaExceeded, result.Error));
        Assert.Equal(AgencyPackage.DefaultFreeQuota, (await ListingsAsync(agent)).Count(listing => listing.Status == ListingStatus.Published));
    }

    [PostgreSqlFact]
    public async Task Importing_one_file_several_times_does_not_repeat_it()
    {
        Guid agent = await AddAgencyAsync();

        Result<BulkImportResult>[] results = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => InScopeAsync(services => Import(services).ExecuteAsync(agent, Rows(20)))));

        Assert.Equal([0, 0, 0, 20], results.Select(result => result.Value.Created).Order());
        Assert.Equal(20, (await ListingsAsync(agent)).Count);
    }

    [PostgreSqlFact]
    public async Task Reviews_written_at_the_same_moment_stay_within_the_day()
    {
        Guid author = Guid.NewGuid();
        var profiles = new List<Guid>();
        for (int index = 0; index < 8; index++)
        {
            var profile = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111223", DateTimeOffset.UtcNow);
            profile.Publish();
            Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TryAddAsync(profile)));
            profiles.Add(profile.Id);
        }

        Result<Review>[] results = await Task.WhenAll(profiles.Select(profile => InScopeAsync(services =>
            new CreateReviewUseCase(
                services.GetRequiredService<IReviewRepository>(),
                services.GetRequiredService<IContractorRepository>(),
                services.GetRequiredService<IAgencyRepository>(),
                TimeProvider.System,
                services.GetRequiredService<IMarketTransactionRunner>(),
                notices: services.GetRequiredService<IOwnerNoticeOutbox>()).ExecuteAsync(author, new CreateReviewCommand(profile, ReviewSubjectType.Contractor, 1, null)))));

        Assert.Equal(CreateReviewUseCase.MaximumPerDay, results.Count(result => result.IsSuccess));
        Assert.All(results.Where(result => result.IsFailure), result => Assert.Equal(ReviewErrors.TooManyToday, result.Error));

        // The owners hear of those that were saved (ADR-0325).
        IReadOnlyList<OwnerNotice> waiting = await InScopeAsync(services => services.GetRequiredService<IOwnerNoticeOutbox>().ListWaitingAsync(1000));
        Assert.All(results.Where(result => result.IsSuccess), result =>
            Assert.Equal(OwnerNoticeKind.ContractorReviewed, Assert.Single(waiting, notice => notice.SubjectId == result.Value.Id).Kind));
    }

    [PostgreSqlFact]
    public async Task Emails_about_reviews_are_turned_off_and_on_however_often_it_is_asked()
    {
        Guid owner = Guid.NewGuid(), other = Guid.NewGuid();
        await SetAsync(other, enabled: false);

        Assert.Equal((false, true), await StoppedAsync());
        foreach (bool enabled in new[] { false, true })
        {
            await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => SetAsync(owner, enabled)));
            Assert.Equal((!enabled, true), await StoppedAsync());
        }

        async Task SetAsync(Guid user, bool enabled) =>
            Assert.True((await InScopeAsync(services => new SetReviewEmailsUseCase(services.GetRequiredService<IReviewEmailStore>()).ExecuteAsync(user, enabled))).IsSuccess);

        async Task<(bool Owner, bool Other)> StoppedAsync() =>
            await InScopeAsync(async services => (
                await services.GetRequiredService<IReviewEmailStore>().AreStoppedAsync(owner),
                await services.GetRequiredService<IReviewEmailStore>().AreStoppedAsync(other)));
    }

    [PostgreSqlFact]
    public async Task A_button_pressed_several_times_saves_once_and_says_so()
    {
        Guid user = Guid.NewGuid(), owner = Guid.NewGuid();
        var details = new SaveContractorCommand("مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222");

        Result<Contractor>[] profiles = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreateContractorUseCase(services.GetRequiredService<IContractorRepository>(), TimeProvider.System).ExecuteAsync(owner, details))));
        AssertOnce(profiles, ContractorErrors.AlreadyExists);

        Contractor profile = profiles.Single(result => result.IsSuccess).Value;
        profile.Publish();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TrySaveAsync(profile, profile.Version)));

        Result<Review>[] reviews = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreateReviewUseCase(
                services.GetRequiredService<IReviewRepository>(),
                services.GetRequiredService<IContractorRepository>(),
                services.GetRequiredService<IAgencyRepository>(),
                TimeProvider.System,
                services.GetRequiredService<IMarketTransactionRunner>()).ExecuteAsync(user, new CreateReviewCommand(profile.Id, ReviewSubjectType.Contractor, 5, null)))));
        AssertOnce(reviews, ReviewErrors.AlreadyReviewed);

        Guid reviewId = reviews.Single(result => result.IsSuccess).Value.Id;
        async Task<Result> ReplyAsync(string? text) => await InScopeAsync(services => new ReplyToReviewUseCase(
            services.GetRequiredService<IReviewRepository>(),
            services.GetRequiredService<IContractorRepository>(),
            services.GetRequiredService<IAgencyRepository>(),
            TimeProvider.System).ExecuteAsync(owner, reviewId, text));
        Assert.True((await ReplyAsync("شكراً لك")).IsSuccess);
        Assert.Equal("شكراً لك", (await InScopeAsync(services => services.GetRequiredService<IReviewRepository>().ListBySubjectAsync(profile.Id, 0, 5))).Single().Reply?.Text);
        Assert.True((await ReplyAsync(null)).IsSuccess);
        Assert.Null((await InScopeAsync(services => services.GetRequiredService<IReviewRepository>().FindByIdAsync(reviewId)))?.Reply);

        AssertOnce(await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new DeleteReviewUseCase(services.GetRequiredService<IReviewRepository>()).ExecuteAsync(user, reviewId)))), ReviewErrors.NotFound);

        Result<SavedSearch>[] searches = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreateSavedSearchUseCase(
                services.GetRequiredService<ISavedSearchStore>(),
                services.GetRequiredService<IMarketTransactionRunner>(),
                TimeProvider.System).ExecuteAsync(user, "بحثي", "city=Aleppo"))));
        AssertOnce(searches, SavedSearchErrors.Duplicate);
    }

    [PostgreSqlFact]
    public async Task One_payment_and_one_moderator_are_added_once_and_removed_once()
    {
        Guid listing = Guid.NewGuid(), user = Guid.NewGuid(), moderator = Guid.NewGuid();
        var price = new PaymentPrice(50_000m, "SYP");

        // The use cases look first; these are the requests that got past it together.
        bool[] orders = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            services.GetRequiredService<IPaymentOrderStore>().TryAddAsync(PaymentOrder.Create(
                Guid.NewGuid(), user, PaymentProduct.FeaturedListing7Days, listing, price, PaymentMethod.BankTransfer, "REF12345", DateTimeOffset.UtcNow)))));
        bool[] added = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            services.GetRequiredService<IModeratorRepository>().TryAddAsync(new Moderator(moderator, DateTimeOffset.UtcNow, user)))));
        bool[] removed = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            services.GetRequiredService<IModeratorRepository>().RemoveAsync(moderator))));

        Assert.Single(orders, done => done);
        Assert.Single(added, done => done);
        Assert.Single(removed, done => done);
    }

    private static void AssertOnce(Result[] results, Error otherwise)
    {
        Assert.Single(results, result => result.IsSuccess);
        Assert.All(results.Where(result => !result.IsSuccess), result => Assert.Equal(otherwise, result.Error));
    }

    [PostgreSqlFact]
    public async Task One_new_listing_sent_several_times_is_added_once()
    {
        var owner = Guid.NewGuid();
        Guid propertyId = Guid.NewGuid(), listingId = Guid.NewGuid();
        var command = new CreatePropertyCommand(PropertyCategory.Apartment, new PropertyAddress(null, null, null, "حلب"), PropertyId: propertyId);

        Result<Guid>[] properties = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreatePropertyUseCase(services.GetRequiredService<IMarketPropertyRepository>()).ExecuteAsync(command, owner))));
        Result<Guid>[] listings = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreateListingUseCase(
                services.GetRequiredService<IMarketListingRepository>(),
                services.GetRequiredService<IPropertyListingAuthorizationChecker>(),
                services.GetRequiredService<IMarketTransactionRunner>()).ExecuteAsync(propertyId, owner, listingId))));

        Assert.Equal(propertyId, Assert.Single(properties, result => result.IsSuccess).Value);
        Assert.All(properties.Where(result => !result.IsSuccess), result => Assert.Equal(CreatePropertyErrors.IdentifierTaken, result.Error));
        Assert.Equal(listingId, Assert.Single(listings, result => result.IsSuccess).Value);
        Assert.All(listings.Where(result => !result.IsSuccess), result => Assert.Equal(CreateListingErrors.IdentifierTaken, result.Error));
        Assert.Equal(listingId, Assert.Single(await ListingsAsync(owner)).Id);
    }

    [PostgreSqlFact]
    public async Task One_photo_sent_or_deleted_several_times_is_added_and_deleted_once()
    {
        Guid agent = await AddAgencyAsync();
        await InScopeAsync(services => Import(services).ExecuteAsync(agent, Rows(1)));
        Guid listingId = Assert.Single(await ListingsAsync(agent)).Id;
        var photoId = Guid.NewGuid();
        var storage = new PhotoFiles();
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        Result<ListingPhoto>[] results = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
        {
            IPhotoFileDeletionStore queue = services.GetRequiredService<IPhotoFileDeletionStore>();
            return new UploadListingPhotoUseCase(
                services.GetRequiredService<IMarketListingRepository>(),
                services.GetRequiredService<IListingPhotoRepository>(),
                storage,
                services.GetRequiredService<IMarketTransactionRunner>(),
                TimeProvider.System,
                queue,
                new PhotoFileRemover(queue, storage)).ExecuteAsync(listingId, agent, new MemoryStream(png), photoId);
        })));

        ListingPhoto photo = Assert.Single(await InScopeAsync(services =>
            services.GetRequiredService<IListingPhotoRepository>().ListByListingAsync(listingId)));
        Assert.Equal(photoId, photo.Id);
        Assert.All(results, result => Assert.Equal(photo.StorageKey, result.Value.StorageKey));
        Assert.Equal(photo.StorageKey, Assert.Single(storage.Files).Key);

        // Deleted by a double press: everyone is told that it is gone, or that it was not there.
        Result[] deletions = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new DeleteListingPhotoUseCase(
                services.GetRequiredService<IMarketListingRepository>(),
                services.GetRequiredService<IListingPhotoRepository>(),
                new PhotoFileRemover(services.GetRequiredService<IPhotoFileDeletionStore>(), storage),
                services.GetRequiredService<IMarketTransactionRunner>()).ExecuteAsync(listingId, photoId, agent))));

        Assert.Contains(deletions, result => result.IsSuccess);
        Assert.All(deletions.Where(result => !result.IsSuccess), result => Assert.Equal(ListingPhotoErrors.PhotoNotFound, result.Error));
        Assert.Empty(storage.Files);
    }

    [PostgreSqlFact]
    public async Task One_project_and_one_package_sent_several_times_are_added_once()
    {
        Guid owner = await AddAgencyAsync();
        Agency agency = (await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>().FindByOwnerAsync(owner)))!;
        Guid projectId = Guid.NewGuid(), packageId = Guid.NewGuid();
        var command = new SaveOffPlanProjectCommand("مشروع", null, "Aleppo", "الشهباء", ConstructionStatus.Planned, 10, null, null, null);

        Result<OffPlanProject>[] projects = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new CreateOffPlanProjectUseCase(
                services.GetRequiredService<IAgencyRepository>(),
                services.GetRequiredService<IOffPlanProjectRepository>(),
                TimeProvider.System).ExecuteAsync(owner, command, projectId))));
        Result<AgencyPackage>[] packages = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new AssignAgencyPackageUseCase(
                services.GetRequiredService<IAgencyRepository>(),
                services.GetRequiredService<IAgencyPackageRepository>(),
                services.GetRequiredService<IMarketTransactionRunner>(),
                services.GetRequiredService<IModerationLog>(),
                services.GetRequiredService<IOwnerNoticeOutbox>(),
                TimeProvider.System).ExecuteAsync(agency.Id, Guid.NewGuid(), 50, 30, null, packageId))));

        Assert.Equal(projectId, Assert.Single(projects, result => result.IsSuccess).Value.Id);
        Assert.All(projects.Where(result => !result.IsSuccess), result => Assert.Equal(OffPlanProjectErrors.IdentifierTaken, result.Error));
        Assert.Equal(packageId, Assert.Single(packages, result => result.IsSuccess).Value.Id);
        Assert.All(packages.Where(result => !result.IsSuccess), result => Assert.Equal(AgencyPackageErrors.IdentifierTaken, result.Error));
        Assert.Single(await InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().ListByAgencyAsync(agency.Id)));
        Assert.Single(await InScopeAsync(services => services.GetRequiredService<IAgencyPackageRepository>().ListByAgencyAsync(agency.Id)));
    }

    [PostgreSqlFact]
    public async Task Sign_in_codes_do_not_pass_the_limit_of_a_number()
    {
        var sender = new CountingSender();

        Result<DateTimeOffset>[] results = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => InScopeAsync(services =>
            new RequestEmailVerificationUseCase(
                services.GetRequiredService<IEmailVerificationChallengeRepository>(),
                services.GetRequiredService<IEmailAccountRepository>(),
                services.GetRequiredService<IIdentityUnitOfWork>(),
                sender,
                TimeProvider.System,
                new SignInCodeBudget()).ExecuteAsync("u963933123457@example.test"))));

        Assert.Equal(RequestEmailVerificationUseCase.MaximumCodesPerWindow, results.Count(result => result.IsSuccess));
        Assert.Equal(RequestEmailVerificationUseCase.MaximumCodesPerWindow, sender.Sent);
    }

    /// <summary>Each request has a scope, and so a connection, of its own.</summary>
    /// <summary>Moderators hear of what makes a published listing another one, and of nothing else (ADR-0204).</summary>
    [PostgreSqlFact]
    public async Task What_changes_on_a_published_listing_waits_for_a_moderator()
    {
        Guid agent = await AddAgencyAsync(), moderator = Guid.NewGuid();
        await InScopeAsync(services => Import(services).ExecuteAsync(agent, Rows(1)));
        MarketListing draft = Assert.Single(await ListingsAsync(agent));
        Guid id = draft.Id, propertyId = draft.SubjectReference.SubjectId;

        // A draft is nobody's business yet.
        await RenameAsync("شقة في حلب");
        Assert.Null(await FindAsync());

        MarketListing published = Assert.Single(await ListingsAsync(agent));
        published.Publish(DateTimeOffset.UtcNow);
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IMarketListingRepository>().TrySaveAsync(published, published.Version)));

        // The price, the same headline and the number of rooms are not noted.
        await UpdateAsync(listing => new(listing.Version, false, null, true, listing.Headline, true, ListingPrice.OnRequest(), false, null));
        await ChangePropertyAsync("حلب", rooms: 4);
        Assert.Null(await FindAsync());

        // What the owner says about the property is (ADR-0218).
        await DescribeAsync("مع مصعد\n\nوشرفة");
        ListingChanges described = (await FindAsync())!;
        Assert.Equal((ListingChange.Description, null), (described.What, described.PreviousHeadline));
        Assert.Equal("مع مصعد\n\nوشرفة", Assert.Single(await ListingsAsync(agent)).Description!.Value);
        Assert.True((await AcceptAsync(described.LastAt)).IsSuccess);
        await DescribeAsync("مع مصعد\n\nوشرفة");
        Assert.Null(await FindAsync());

        await RenameAsync("شقة في دمشق");
        await RenameAsync("شقة فاخرة في دمشق");
        ListingChanges first = (await FindAsync())!;
        Assert.Equal((ListingChange.Headline, "شقة في حلب"), (first.What, first.PreviousHeadline));
        Assert.True(first.LastAt > first.FirstAt);
        await ChangePropertyAsync("دمشق", rooms: 4);
        ListingChanges both = (await FindAsync())!;
        Assert.Equal((ListingChange.Headline | ListingChange.Property, "شقة في حلب", first.FirstAt), (both.What, both.PreviousHeadline, both.FirstAt));
        Assert.True(await IsListedAsync());

        // Somebody who looked before the last change has not seen everything.
        Assert.Equal(ModerationErrors.ConcurrentModification, (await AcceptAsync(first.LastAt)).Error);
        Assert.True((await AcceptAsync(both.LastAt)).IsSuccess);
        Assert.True((await AcceptAsync(both.LastAt)).IsSuccess);
        Assert.False(await IsListedAsync());
        Assert.Equal([ModerationLogAction.ListingChangesAccepted, ModerationLogAction.ListingChangesAccepted], await LoggedAsync());

        // The price that a moderator accepts replaces the earlier one, and needs a listing (ADR-0272).
        foreach (decimal price in new[] { 30m, 12.35m })
            Assert.True((await AcceptPriceAsync(id, price)).IsSuccess);
        Assert.Equal(12.35m, await InScopeAsync(services => services.GetRequiredService<PlatformDbContext>().MarketAcceptedPrices
            .Where(accepted => accepted.ListingId == id).Select(accepted => accepted.PricePerSquareMeter).SingleAsync()));
        Assert.Equal(ModerationErrors.ListingNotFound, (await AcceptPriceAsync(Guid.NewGuid(), 30m)).Error);
        Assert.Equal(2, (await LoggedAsync()).Count(action => action == ModerationLogAction.UnusualPriceAccepted));

        // Taking the listing down is an answer too, and what is corrected then is seen before it is back.
        await RenameAsync("شقة");
        Assert.True((await InScopeAsync(services => new ModerateListingUseCase(
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IListingReportRepository>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            services.GetRequiredService<IOwnerNoticeOutbox>(),
            TimeProvider.System,
            services.GetRequiredService<IListingChangeStore>(),
            services.GetRequiredService<IListingPromotionStore>()).ExecuteAsync(id, moderator, ModerationAction.Suspend, "إعلان آخر"))).IsSuccess);
        await RenameAsync("شقة في حلب");
        await ChangePropertyAsync("حلب", rooms: 4);
        Assert.Null(await FindAsync());

        Task<Result> AcceptPriceAsync(Guid listingId, decimal price) => InScopeAsync(services => new AcceptUnusualPriceUseCase(
            services.GetRequiredService<IAcceptedPriceStore>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            TimeProvider.System).ExecuteAsync(listingId, moderator, new AcceptedPrice(TransactionIntent.Sell, Currency.Create("USD"), price)));

        Task<ListingChanges?> FindAsync() => InScopeAsync(services => services.GetRequiredService<IListingChangeStore>().FindAsync(id));

        Task<bool> IsListedAsync() => InScopeAsync(async services =>
            (await new ListChangedListingsUseCase(services.GetRequiredService<IListingChangeStore>(), services.GetRequiredService<IMarketListingRepository>())
                .ExecuteAsync()).Any(item => item.Listing.Id == id));

        Task<IEnumerable<ModerationLogAction>> LoggedAsync() => InScopeAsync(async services =>
            (await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Listing, id, 10)).Select(item => item.Entry.Action));

        Task<Result> AcceptAsync(DateTimeOffset lastAt) => InScopeAsync(services => new AcceptListingChangesUseCase(
            services.GetRequiredService<IListingChangeStore>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            TimeProvider.System).ExecuteAsync(id, moderator, lastAt));

        Task RenameAsync(string headline) =>
            UpdateAsync(listing => new(listing.Version, false, null, true, new ListingHeadline(headline), false, null, false, null));

        Task DescribeAsync(string text) => UpdateAsync(listing =>
            new(listing.Version, false, null, false, null, false, null, false, null, UpdateDescription: true, Description: new ListingDescription(text)));

        async Task UpdateAsync(Func<MarketListing, UpdateListingPatch> patch)
        {
            MarketListing listing = Assert.Single(await ListingsAsync(agent));
            Assert.True((await InScopeAsync(services => new UpdateListingUseCase(
                services.GetRequiredService<IMarketListingRepository>(),
                services.GetRequiredService<IMarketTransactionRunner>(),
                timeProvider: TimeProvider.System,
                changes: Recorder(services)).ExecuteAsync(id, agent, patch(listing)))).IsSuccess);
        }

        async Task ChangePropertyAsync(string city, int rooms) => Assert.True((await InScopeAsync(async services =>
        {
            IMarketPropertyRepository properties = services.GetRequiredService<IMarketPropertyRepository>();
            long version = (await properties.FindByIdAsync(propertyId))!.Version;
            return await new UpdatePropertyUseCase(properties, Recorder(services)).ExecuteAsync(
                propertyId,
                agent,
                new UpdatePropertyCommand(version, new CreatePropertyCommand(PropertyCategory.Apartment, new PropertyAddress(null, null, null, city, governorate: SyrianGovernorate.Aleppo), TotalRooms: rooms)));
        })).IsSuccess);

        static ListingChangeRecorder Recorder(IServiceProvider services) =>
            new(ReviewBeforePublicationMode.NewPublishers, services.GetRequiredService<IListingChangeStore>(), TimeProvider.System);
    }

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    private async Task<Guid> AddAgencyAsync()
    {
        var owner = Guid.NewGuid();
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>()
            .TryAddAsync(Agency.Create(Guid.NewGuid(), owner, "مكتب", null, "Aleppo", "حلب"))));
        return owner;
    }

    private Task<IReadOnlyList<MarketListing>> ListingsAsync(Guid publisher) =>
        InScopeAsync(services => services.GetRequiredService<IMarketListingRepository>().FindByPublisherUserIdAsync(publisher));

    private static BulkImportListingsUseCase Import(IServiceProvider services) =>
        new(
            services.GetRequiredService<IAgencyRepository>(),
            services.GetRequiredService<IMarketPropertyRepository>(),
            services.GetRequiredService<IMarketListingRepository>(),
            services.GetRequiredService<IImportedListingQuery>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            TimeProvider.System);

    private static BulkImportRow[] Rows(int count) =>
        [.. Enumerable.Range(1, count).Select(i => new BulkImportRow("Apartment", "حلب", "Aleppo", null, $"شقة رقم {i}", "Owner", "Sell", 50_000m + i, "USD", false, true, false))];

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

    private sealed class CountingSender : IOtpSender
    {
        private int _sent;

        public int Sent => _sent;

        public Task SendAsync(EmailAddress email, string code, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _sent);
            return Task.CompletedTask;
        }
    }
}
