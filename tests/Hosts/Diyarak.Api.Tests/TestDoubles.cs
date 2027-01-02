using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

internal sealed class DirectResolver : IExternalIdentityResolver
{
    public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, Guid? sessionId = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Guid.TryParse(identity.Subject, out Guid id) ? id : (Guid?)null);
}

internal sealed class InMemoryModerationLog : Diyarak.Market.Application.Moderation.IModerationLog
{
    private readonly List<Diyarak.Market.Application.Moderation.ModerationLogEntry> _entries = [];

    public IReadOnlyDictionary<Guid, string> Emails { get; init; } = new Dictionary<Guid, string>();

    public IReadOnlyList<Diyarak.Market.Application.Moderation.ModerationLogEntry> Entries
    {
        get
        {
            lock (_entries)
                return [.. _entries];
        }
    }

    public Task AppendAsync(Diyarak.Market.Application.Moderation.ModerationLogEntry entry, CancellationToken cancellationToken = default)
    {
        lock (_entries)
            _entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<Diyarak.Market.Application.Moderation.ModerationLogPage> ListAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        List<Diyarak.Market.Application.Moderation.ModerationLogEntry> newestFirst = [.. Entries.OrderByDescending(entry => entry.OccurredAt).ThenByDescending(entry => entry.Id)];
        return Task.FromResult(new Diyarak.Market.Application.Moderation.ModerationLogPage(
            [.. newestFirst.Skip(skip).Take(take).Select(entry => new Diyarak.Market.Application.Moderation.ModerationLogItem(
                entry,
                Emails.GetValueOrDefault(entry.ModeratorUserId),
                entry.SubjectType == Diyarak.Market.Application.Moderation.ModerationLogSubject.Moderator ? Emails.GetValueOrDefault(entry.SubjectId) : null))],
            newestFirst.Count > skip + take));
    }

    public Task<IReadOnlyList<Diyarak.Market.Application.Moderation.ModerationLogItem>> ListForSubjectAsync(
        Diyarak.Market.Application.Moderation.ModerationLogSubject subjectType,
        Guid subjectId,
        int take,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Moderation.ModerationLogItem>>(
            [.. Entries
                .Where(entry => entry.SubjectType == subjectType && entry.SubjectId == subjectId)
                .OrderByDescending(entry => entry.OccurredAt).ThenByDescending(entry => entry.Id)
                .Take(take)
                .Select(entry => new Diyarak.Market.Application.Moderation.ModerationLogItem(entry, Emails.GetValueOrDefault(entry.ModeratorUserId)))]);
}

internal sealed class PassThroughTransactionRunner : IMarketTransactionRunner
{
    public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) =>
        operation(cancellationToken);

    public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
        operation(cancellationToken);
}

internal sealed class EmptyListingRepository : IMarketListingRepository
{
    public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        Task.FromResult<MarketListing?>(null);

    public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MarketListing>>([]);

    public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

internal sealed class AnyProperty : IMarketPropertyRepository
{
    public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
        Task.FromResult<MarketProperty?>(
            new MarketProperty(propertyId, Diyarak.Market.Property.PropertyCategory.Apartment,
                new Diyarak.Market.Property.PropertyAddress(null, null, null, "Damascus")));

    public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MarketProperty>>([]);

    public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

/// <summary>Flats of 120 square metres in al-Mazzeh, each with its owner.</summary>
internal sealed class OwnedProperties : IMarketPropertyRepository
{
    public Dictionary<Guid, Guid> Owners { get; } = [];

    public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Owners.TryGetValue(propertyId, out Guid owner)
            ? new MarketProperty(propertyId, Diyarak.Market.Property.PropertyCategory.Apartment,
                new Diyarak.Market.Property.PropertyAddress(null, null, null, "دمشق", governorate: Diyarak.Market.Property.SyrianGovernorate.Damascus, district: "المزة"),
                livingArea: new Diyarak.Platform.Domain.Primitives.Area(120m, Diyarak.Platform.Domain.Primitives.AreaUnit.SquareMeter), ownerUserId: owner)
            : null);

    public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MarketProperty>>([]);

    public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

internal sealed class EmptyListingPhotoRepository : IProjectPhotoRepository, IContractorPhotoRepository
{
    public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingPhoto>>([]);

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>>(new Dictionary<Guid, IReadOnlyList<ListingPhoto>>());

    public Task<ListingPhoto?> FindAsync(Guid listingId, Guid photoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ListingPhoto?>(null);

    public Task<bool> TryAddAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task DeleteAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> TryReorderAsync(Guid listingId, IReadOnlyList<Guid> photoIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}

internal sealed class EmptyAgencyRepository : IAgencyRepository
{
    public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Agency?>(null);

    public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Agency?>(null);

    public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

    public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

    public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Agency>>([]);

    public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

internal sealed class EmptyAgencyDirectoryQuery : IAgencyDirectoryQuery
{
    public Task<AgencyDirectoryPage> ListAsync(string? governorate, IReadOnlyCollection<string> words, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new AgencyDirectoryPage([], false));
}

internal sealed class EmptyContractorDirectoryQuery : IContractorDirectoryQuery
{
    public Task<ContractorDirectoryPage> ListAsync(string? governorate, ContractorSpecialty? specialty, IReadOnlyCollection<string> words, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContractorDirectoryPage([], false));
}

internal sealed class EmptyAgencyNameQuery : IAgencyNameQuery
{
    public Task<IReadOnlyList<NamedAgency>> ListAsync(bool verifiedOnly, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NamedAgency>>([]);
}

internal sealed class EmptyAgencyModerationQuery : IAgencyModerationQuery
{
    public Task<AgencyForModerationPage> SearchAsync(string? nameContains, string? ownerEmail, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new AgencyForModerationPage([], false));

    public Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<AgencyForModeration?>(null);
}

internal sealed class EmptyPackageRepository : IAgencyPackageRepository
{
    public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
        Task.FromResult<AgencyPackage?>(null);

    public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<AgencyPackage?>(null);

    public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgencyPackage>>([]);

    public Task<bool> TryAddAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

/// <summary>Answers whether a publisher was published before (ADR-0108); nobody was, unless set.</summary>
internal sealed class StubPublicationHistory : Diyarak.Market.Application.Moderation.IPublicationHistory
{
    public bool HasPublished { get; set; }

    public Task<bool> HasPublishedAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult(HasPublished);
}

internal sealed class ZeroActiveListingCounter : IActiveListingCounter
{
    public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> HoldAndCountActiveAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);
}

internal sealed class EmptyContractorRepository : IContractorRepository
{
    public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Contractor?>(null);

    public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Contractor?>(null);

    public Task<bool> TryAddAsync(Contractor contractor, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>?>(true ? [] : null);
}

internal sealed class EmptyReviewRepository : IReviewRepository, IReviewModerationQuery, IReviewNewsQuery
{
    public Task<ReviewNews> ListAsync(Guid userId, DateTimeOffset since, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReviewNews([], []));

    public Task<ReviewModerationPage> ListRecentAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReviewModerationPage([], false));

    public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult<Review?>(null);

    public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Review?>(null);

    public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Review>>([]);

    public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
        Task.FromResult<(double, int)?>(null);

    public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

    public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

internal sealed class EmptyProjectReportRepository : IProjectReportRepository
{
    public Task AddAsync(ProjectReport report, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<int> CountRecentAsync(Guid projectId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> DeleteByProjectAsync(Guid projectId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<ProjectModerationPage> ListAsync(ProjectModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ProjectModerationPage([], false));
}

internal sealed class EmptyContractorReportRepository : IContractorReportRepository
{
    public Task AddAsync(ContractorReport report, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<int> CountRecentAsync(Guid contractorId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> DeleteByContractorAsync(Guid contractorId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<ContractorModerationPage> ListAsync(ContractorModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContractorModerationPage([], false));
}

internal sealed class EmptyAgencyReportRepository : IAgencyReportRepository
{
    public Task AddAsync(AgencyReport report, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<int> CountRecentAsync(Guid agencyId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> DeleteByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<ReportedAgencyPage> ListAsync(AgencyModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReportedAgencyPage([], false));
}

internal sealed class EmptyReviewReportRepository : IReviewReportRepository
{
    public Task AddAsync(ReviewReport report, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<int> CountRecentAsync(Guid reviewId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<int> DeleteByReviewAsync(Guid reviewId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<ReportedReviewPage> ListReportedAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ReportedReviewPage([], false));
}

internal sealed class NullFavoriteStore : IListingFavoriteStore
{
    public Task<IReadOnlyList<Diyarak.Market.Application.Favorites.FavoritePriceChange>> ListPriceChangesAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Favorites.FavoritePriceChange>>([]);

    public Task<bool> AddAsync(Guid userId, Guid listingId, Diyarak.Market.Listing.ListingPrice? price, DateTimeOffset savedAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task RemoveAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<int> CountPublishedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<bool> ContainsAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<int> CountForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(Guid userId, int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);

    public Task<IReadOnlyList<EndedFavorite>> ListEndedAsync(Guid userId, DateTimeOffset closedAfter, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EndedFavorite>>([]);
}

/// <summary>Counts requests for numbers only; views are not asked for.</summary>
internal sealed class CountingRequestStore : IListingStatisticsStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, int> _requests = new();

    public Task IncrementAsync(Guid listingId, DateOnly day, ListingStatistic statistic, CancellationToken cancellationToken = default)
    {
        if (statistic == ListingStatistic.ContactReveal)
            _requests.AddOrUpdate(listingId, 1, (_, count) => count + 1);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ListingDailyStatistics>> ListDailyAsync(Guid listingId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingDailyStatistics>>([]);

    public Task<IReadOnlyList<ListingStatisticsTotals>> SumAsync(IReadOnlyCollection<Guid> listingIds, DateOnly from, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingStatisticsTotals>>(
            [.. _requests.Where(pair => listingIds.Contains(pair.Key)).Select(pair => new ListingStatisticsTotals(pair.Key, 0, pair.Value))]);
}

internal sealed class NullStatisticsStore : IListingStatisticsStore
{
    public Task IncrementAsync(Guid listingId, DateOnly day, ListingStatistic statistic, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<ListingDailyStatistics>> ListDailyAsync(Guid listingId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingDailyStatistics>>([]);

    public Task<IReadOnlyList<ListingStatisticsTotals>> SumAsync(IReadOnlyCollection<Guid> listingIds, DateOnly from, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingStatisticsTotals>>([]);
}

/// <summary>Records the decisions moderators make, as the notices they would send (ADR-0094, ADR-0096).</summary>
internal sealed class RecordingOwnerNoticeOutbox : Diyarak.Market.Application.Moderation.IOwnerNoticeOutbox
{
    public List<(Guid SubjectId, Diyarak.Market.Application.Moderation.OwnerNoticeKind Decision)> Decisions { get; } = [];

    public Task RecordAsync(Guid subjectId, Diyarak.Market.Application.Moderation.OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default)
    {
        lock (Decisions)
            Decisions.Add((subjectId, decision));

        return Task.CompletedTask;
    }

    public Task<int> ExpireAsync(DateTimeOffset recordedBefore, DateTimeOffset processedAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task<IReadOnlyList<Diyarak.Market.Application.Moderation.OwnerNotice>> ListWaitingAsync(int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Moderation.OwnerNotice>>([]);

    public Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> TryCompleteAsync(Diyarak.Market.Application.Moderation.OwnerNotice notice, Diyarak.Market.Application.Moderation.OwnerNoticeOutcome outcome, DateTimeOffset processedAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task SetOutcomeAsync(Guid noticeId, Diyarak.Market.Application.Moderation.OwnerNoticeOutcome outcome, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class NullAlertNotifier : ISavedSearchAlertNotifier
{
    public Task<Diyarak.Market.Application.MessageDelivery> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default) =>
        Task.FromResult(Diyarak.Market.Application.MessageDelivery.Sent);
}

internal sealed class NullOtpSender : IOtpSender
{
    public Task SendAsync(EmailAddress email, string code, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class NullEmailChangeNotifier : IEmailChangeNotifier
{
    public Task NotifyAsync(EmailAddress oldEmail) => Task.CompletedTask;
}

internal sealed class NullAccessTokenIssuer : IAccessTokenIssuer
{
    public string Issuer => "test";

    public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null) =>
        new("test-token", DateTimeOffset.UtcNow.AddMinutes(5));
}

internal sealed class NullEmailLookup : IAccountEmailLookup
{
    public Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<EmailAddress?>(null);
}

/// <summary>Moderators added from the panel, and the accounts that signed in with each email address.</summary>
internal sealed class InMemoryModerators
    : Diyarak.Market.Application.Moderation.IModeratorRepository, Diyarak.Market.Application.Moderation.IAccountDirectory
{
    private readonly List<Diyarak.Market.Application.Moderation.Moderator> _stored = [];

    public Dictionary<string, Guid> Accounts { get; } = [];

    public Task<Guid?> FindUserIdAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.TryGetValue(email.Value, out Guid id) ? id : (Guid?)null);

    public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        lock (_stored)
            return Task.FromResult(_stored.Exists(moderator => moderator.UserId == userId));
    }

    public Task<IReadOnlyList<Diyarak.Market.Application.Moderation.ModeratorItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        lock (_stored)
        {
            return Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Moderation.ModeratorItem>>(
                [.. _stored.Select(moderator => new Diyarak.Market.Application.Moderation.ModeratorItem(
                    moderator,
                    Accounts.FirstOrDefault(pair => pair.Value == moderator.UserId).Key))]);
        }
    }

    public Task<bool> TryAddAsync(Diyarak.Market.Application.Moderation.Moderator moderator, CancellationToken cancellationToken = default)
    {
        lock (_stored)
            _stored.Add(moderator);
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        lock (_stored)
            return Task.FromResult(_stored.RemoveAll(moderator => moderator.UserId == userId) > 0);
    }
}

/// <summary>Finds no due listings; listings in <see cref="FeaturedUntil"/> were featured until then (ADR-0110).</summary>
internal sealed class StubStaleListingQuery : IStaleListingQuery
{
    public Dictionary<Guid, DateTimeOffset> FeaturedUntil { get; } = [];

    public Task<IReadOnlyList<Guid>> ListDueForConfirmationRequestAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListDueForExpiryAsync(DateTimeOffset since, DateTimeOffset askedBefore, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<bool> WasFeaturedSinceAsync(Guid listingId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(FeaturedUntil.TryGetValue(listingId, out DateTimeOffset until) && until > since);

    public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> FindFeaturedUntilAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, DateTimeOffset>>(
            FeaturedUntil.Where(item => listingIds.Contains(item.Key)).ToDictionary(item => item.Key, item => item.Value));
}

internal sealed class NoEndingPackages : Diyarak.Market.Application.Agencies.IEndingPackageQuery
{
    public Task<IReadOnlyList<Guid>> ListUnannouncedAsync(
        DateTimeOffset now, DateTimeOffset endingBefore, DateTimeOffset assignedBefore, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);
}

internal sealed class NoReturnedAccounts : Diyarak.Market.Application.Accounts.IReturnedAccountQuery
{
    public Task<IReadOnlyList<Guid>> ListAsync(int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);
}
