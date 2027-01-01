using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlAccountErasureStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task An_account_that_came_back_is_found_and_can_be_erased_again()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        Guid returned = Guid.NewGuid();
        Seed(context, returned, "u963911111111@example.test", amount: 10);
        Seed(context, Guid.NewGuid(), "u963922222222@example.test", amount: 20);
        context.ErasedAccounts.AddRange(new ErasedAccountRecord { UserId = returned }, new ErasedAccountRecord { UserId = Guid.NewGuid() });
        await context.SaveChangesAsync();
        var query = new PostgreSqlReturnedAccountQuery(context);

        Assert.Equal([returned], await query.ListAsync(10));
        Assert.Equal(AccountErasureStatus.Erased, (await new PostgreSqlAccountErasureStore(context).EraseAsync(returned)).Status);
        Assert.Empty(await query.ListAsync(10));
        Assert.Equal(2, await context.ErasedAccounts.CountAsync());
    }

    [Fact]
    public async Task An_owner_who_came_back_with_an_agency_is_erased_with_it()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        Guid owner = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        foreach ((Guid user, string email) in ((Guid, string)[])[(owner, "u963911111111@example.test"), (other, "u963922222222@example.test")])
        {
            Seed(context, user, email, amount: 10);
            context.MarketAgencies.Add(new MarketAgencyRecord { Id = Guid.NewGuid(), OwnerUserId = user, Version = 3, Name = "مكتب", City = "دمشق" });
        }

        context.ErasedAccounts.Add(new ErasedAccountRecord { UserId = owner });
        await context.SaveChangesAsync();
        var useCase = new RepeatErasuresUseCase(
            new PostgreSqlReturnedAccountQuery(context),
            new PostgreSqlAgencyRepository(context),
            new PostgreSqlAgencyClosureStore(context),
            new DeleteAccountUseCase(new PostgreSqlAccountErasureStore(context), new PhotoFileRemover(new PostgreSqlPhotoFileDeletionStore(context), new NoStorage())));

        Assert.Equal(new RepeatedErasures(1, 0), await useCase.ExecuteAsync(10));
        Assert.Equal(new RepeatedErasures(0, 0), await useCase.ExecuteAsync(10));
        Assert.Equal([other], await context.EmailAccounts.Select(row => row.UserId).ToListAsync());
        Assert.Equal([other], await context.MarketAgencies.Select(row => row.OwnerUserId).ToListAsync());
    }

    private sealed class NoStorage : IListingPhotoStorage
    {
        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task Erase_removes_every_row_of_the_user_and_keeps_other_users_data()
    {
        string database = Guid.NewGuid().ToString();
        Guid user = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        UserData mine;
        UserData theirs;

        await using (PlatformDbContext context = Create(database))
        {
            mine = Seed(context, user, "u963911111111@example.test", amount: 10);
            theirs = Seed(context, other, "u963922222222@example.test", amount: 20);

            // Another user's favorite and review of the deleted user's listing and contractor profile.
            context.MarketListingFavorites.Add(new MarketListingFavoriteRecord { UserId = other, ListingId = mine.ListingId, CreatedAt = Now });
            context.MarketReviews.Add(Review(other, mine.ContractorId));
            ReviewReportSeeding.ReportEveryReview(context);
            await context.SaveChangesAsync();
        }

        AccountErasure erasure;
        await using (PlatformDbContext context = Create(database))
            erasure = await new PostgreSqlAccountErasureStore(context).EraseAsync(user);

        Assert.Equal(AccountErasureStatus.Erased, erasure.Status);
        Assert.Equal([mine.PhotoKey], erasure.PhotoStorageKeys);

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal([user], await context.ErasedAccounts.Select(row => row.UserId).ToListAsync());
            Assert.Equal([mine.PhotoKey], await context.MarketPhotoFileDeletions.Select(queued => queued.StorageKey).ToListAsync());
            Assert.Equal([other], await context.EmailAccounts.Select(row => row.UserId).ToListAsync());
            Assert.Equal([other], await context.MarketReviewEmailStops.Select(row => row.UserId).ToListAsync());
            Assert.Equal([other], await context.MarketContactPhones.Select(row => row.UserId).ToListAsync());
            Assert.Equal(["u963922222222@example.test"], await context.EmailVerificationChallenges.Select(row => row.Email).ToListAsync());
            Assert.Equal([other], await context.UserSessions.Select(row => row.UserId).ToListAsync());
            Assert.Equal([other], await context.ExternalIdentityMappings.Select(row => row.UserId).ToListAsync());
            Assert.Equal([theirs.ListingId], await context.MarketListings.Select(row => row.Id).ToListAsync());
            Assert.Equal([theirs.ListingId], await context.MarketListingPhotos.Select(row => row.ListingId).ToListAsync());
            Assert.Equal([theirs.ListingId], await context.MarketListingDailyStatistics.Select(row => row.ListingId).ToListAsync());
            Assert.Equal([theirs.ListingId], await context.MarketListingPromotions.Select(row => row.ListingId).ToListAsync());
            Assert.Equal([theirs.ListingId], await context.MarketListingReports.Select(row => row.ListingId).ToListAsync());
            Assert.Equal([(theirs.ListingId, 1), (theirs.OrderId, 12)], await context.MarketOwnerNotices.OrderBy(row => row.Kind).Select(row => ValueTuple.Create(row.SubjectId, row.Kind)).ToListAsync());
            Assert.Equal([(other, theirs.ListingId)], await context.MarketListingFavorites.Select(row => ValueTuple.Create(row.UserId, row.ListingId)).ToListAsync());
            Assert.Equal([other], await context.MarketProperties.Select(row => row.OwnerUserId!.Value).ToListAsync());
            Assert.Equal([other], await context.MarketSavedSearches.Select(row => row.UserId).ToListAsync());
            Assert.Equal([theirs.ContractorId], await context.MarketContractors.Select(row => row.Id).ToListAsync());
            // Only the other user's own review is left: theirs of the deleted contractor went too.
            List<MarketReviewRecord> reviews = await context.MarketReviews.ToListAsync();
            Assert.Equal([other], reviews.Select(row => row.AuthorUserId));
            Assert.DoesNotContain(reviews, row => row.SubjectId == mine.ContractorId);
            await ReviewReportSeeding.AssertReportsMatchReviewsAsync(context);

            // Payment orders stay for the accounts, but no longer point at the deleted user.
            List<MarketPaymentOrderRecord> orders = await context.MarketPaymentOrders.OrderBy(row => row.Amount).ToListAsync();
            Assert.Equal([Guid.Empty, other], orders.Select(row => row.UserId));
            Assert.Equal(mine.OrderId, orders[0].Id);
        }
    }

    [Fact]
    public async Task Agency_owner_is_refused_and_nothing_is_removed()
    {
        string database = Guid.NewGuid().ToString();
        Guid user = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            Seed(context, user, "u963933333333@example.test", amount: 10);
            context.MarketAgencies.Add(new MarketAgencyRecord { Id = Guid.NewGuid(), OwnerUserId = user, Version = 1, Name = "مكتب", City = "دمشق" });
            await context.SaveChangesAsync();
        }

        AccountErasure erasure;
        await using (PlatformDbContext context = Create(database))
            erasure = await new PostgreSqlAccountErasureStore(context).EraseAsync(user);

        Assert.Equal(AccountErasureStatus.AgencyOwned, erasure.Status);
        Assert.Empty(erasure.PhotoStorageKeys);

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(1, await context.EmailAccounts.CountAsync());
            Assert.Equal(1, await context.MarketListings.CountAsync());
            Assert.Equal(user, (await context.MarketPaymentOrders.SingleAsync()).UserId);
        }
    }

    [Fact]
    public async Task User_without_data_is_erased_without_error()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());

        AccountErasure erasure = await new PostgreSqlAccountErasureStore(context).EraseAsync(Guid.NewGuid());

        Assert.Equal(AccountErasureStatus.Erased, erasure.Status);
        Assert.Empty(erasure.PhotoStorageKeys);
    }

    private static UserData Seed(PlatformDbContext context, Guid userId, string email, decimal amount)
    {
        Guid listingId = Guid.NewGuid();
        Guid propertyId = Guid.NewGuid();
        Guid contractorId = Guid.NewGuid();
        Guid orderId = Guid.NewGuid();
        string photoKey = $"listings/{listingId}/photo.jpg";

        context.EmailAccounts.Add(new EmailAccountRecord { Email = email, UserId = userId, CreatedAt = Now });
        context.MarketReviewEmailStops.Add(new MarketReviewEmailStopRecord { UserId = userId });
        context.MarketContactPhones.Add(new MarketContactPhoneRecord { UserId = userId, PhoneNumber = "+963944000001" });
        context.EmailVerificationChallenges.Add(new EmailVerificationChallengeRecord { Id = Guid.NewGuid(), Email = email, CodeHash = "hash", IssuedAt = Now, ExpiresAt = Now.AddMinutes(5) });
        context.UserSessions.Add(new UserSessionRecord { Id = Guid.NewGuid(), UserId = userId, CurrentTokenHash = $"token-{userId}", CreatedAt = Now, LastRotatedAt = Now, ExpiresAt = Now.AddDays(30) });
        context.ExternalIdentityMappings.Add(new ExternalIdentityMappingRecord { Issuer = "https://diyarak.app", Subject = userId.ToString("D"), UserId = userId });
        context.MarketProperties.Add(new MarketPropertyRecord { Id = propertyId, OwnerUserId = userId, Version = 1, City = "دمشق" });
        context.MarketListings.Add(new MarketListingRecord { Id = listingId, PublisherUserId = userId, SubjectId = propertyId, SubjectType = "Property", Status = 2, Version = 1 });
        context.MarketListingPhotos.Add(new MarketListingPhotoRecord { Id = Guid.NewGuid(), ListingId = listingId, StorageKey = photoKey, SizeBytes = 10, UploadedAt = Now });
        context.MarketListingDailyStatistics.Add(new MarketListingDailyStatisticsRecord { ListingId = listingId, Day = DateOnly.FromDateTime(Now.UtcDateTime), Views = 3 });
        context.MarketListingPromotions.Add(new MarketListingPromotionRecord { Id = Guid.NewGuid(), ListingId = listingId, OrderId = orderId, StartsAt = Now, EndsAt = Now.AddDays(7) });
        context.MarketListingReports.Add(new MarketListingReportRecord { Id = Guid.NewGuid(), ListingId = listingId, Reason = 1, CreatedAt = Now });
        context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord { Id = Guid.NewGuid(), SubjectId = listingId, Kind = 1, RecordedAt = Now });
        context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord { Id = Guid.NewGuid(), SubjectId = orderId, Kind = 12, RecordedAt = Now });
        context.MarketListingFavorites.Add(new MarketListingFavoriteRecord { UserId = userId, ListingId = listingId, CreatedAt = Now });
        context.MarketSavedSearches.Add(new MarketSavedSearchRecord { Id = Guid.NewGuid(), UserId = userId, Name = "بحث", Query = "q", CreatedAt = Now, LastSeenAt = Now });
        context.MarketContractors.Add(new MarketContractorRecord { Id = contractorId, OwnerUserId = userId, Version = 1, Name = "مقاول", Governorate = "Damascus", Phone = "+963944000001", CreatedAt = Now });
        context.MarketReviews.Add(Review(userId, Guid.NewGuid()));
        context.MarketPaymentOrders.Add(new MarketPaymentOrderRecord
        {
            Id = orderId,
            UserId = userId,
            ListingId = listingId,
            Amount = amount,
            Currency = "USD",
            PayerReference = "REF-12345",
            CreatedAt = Now,
            Status = 1,
        });

        return new UserData(listingId, contractorId, orderId, photoKey);
    }

    private static MarketReviewRecord Review(Guid authorUserId, Guid contractorId) =>
        new()
        {
            Id = Guid.NewGuid(),
            AuthorUserId = authorUserId,
            SubjectId = contractorId,
            SubjectType = (int)ReviewSubjectType.Contractor,
            Rating = 5,
            CreatedAt = Now,
        };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);

    private sealed record UserData(Guid ListingId, Guid ContractorId, Guid OrderId, string PhotoKey);
}
