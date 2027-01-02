using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlAccountDataExportStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Export_says_when_and_why_a_listing_was_closed()
    {
        Guid user = Guid.NewGuid();
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        context.MarketListings.Add(new MarketListingRecord
        {
            Id = Guid.NewGuid(),
            PublisherUserId = user,
            SubjectId = Guid.NewGuid(),
            SubjectType = "Property",
            Status = (int)ListingStatus.Closed,
            ClosureReason = (int)ListingClosureReason.Sold,
            Version = 1,
            FirstPublishedAt = Now.AddDays(-9),
            ClosedAt = Now,
        });
        await context.SaveChangesAsync();

        AccountDataExport export = await new PostgreSqlAccountDataExportStore(context).ExportAsync(user, Now);

        ExportedListing listing = Assert.Single(export.Listings);
        Assert.Equal((ListingClosureReason.Sold, Now.AddDays(-9), Now), (listing.ClosureReason, listing.FirstPublishedAt, listing.ClosedAt));
    }

    [Fact]
    public async Task Export_contains_every_row_of_the_user_and_nothing_of_other_users()
    {
        string database = Guid.NewGuid().ToString();
        Guid user = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        UserData mine;
        UserData theirs;

        await using (PlatformDbContext context = Create(database))
        {
            mine = Seed(context, user, "u963911111111@example.test");
            theirs = Seed(context, other, "u963922222222@example.test");
            AddReview(context, user, theirs.ContractorId);
            AddReview(context, other, mine.ContractorId);

            foreach ((Guid contractorId, int asked) in new[] { (mine.ContractorId, 3), (theirs.ContractorId, 5) })
                context.MarketListingDailyStatistics.Add(new MarketListingDailyStatisticsRecord { ListingId = contractorId, Day = DateOnly.FromDateTime(Now.UtcDateTime), ContactReveals = asked });

            // Another user's favorite of this user's listing belongs to that other user.
            context.MarketListingFavorites.Add(new MarketListingFavoriteRecord { UserId = other, ListingId = mine.ListingId, CreatedAt = Now });
            await context.SaveChangesAsync();
        }

        AccountDataExport export;
        await using (PlatformDbContext context = Create(database))
            export = await new PostgreSqlAccountDataExportStore(context).ExportAsync(user, Now);

        Assert.Equal(Now, export.GeneratedAt);
        Assert.Equal(user, export.UserId);
        Assert.Equal(["u963911111111@example.test"], export.EmailAccounts.Select(account => account.Email));
        Assert.Equal("+963911111111", export.ContactPhone);
        Assert.True(export.ReviewEmailsStopped);
        ExportedSession session = Assert.Single(export.Sessions);
        Assert.Equal(Now.AddDays(30), session.ExpiresAt);
        Assert.Equal(("Chrome", "Android"), (session.Browser, session.Platform));

        ExportedProperty property = Assert.Single(export.Properties);
        Assert.Equal(mine.PropertyId, property.Id);
        Assert.Equal(PropertyCategory.House, property.Category);
        Assert.Equal(SyrianGovernorate.Aleppo, property.Governorate);
        Assert.Equal(33.5138, property.Latitude);
        Assert.Equal(new ExportedArea(120m, AreaUnit.SquareMeter), property.LivingArea);
        Assert.Null(property.UsableArea);
        Assert.Equal([PropertyFeature.Elevator, PropertyFeature.BalconyOrTerrace], property.Features);

        ExportedListing listing = Assert.Single(export.Listings);
        Assert.Equal(mine.ListingId, listing.Id);
        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Equal("بيت للبيع", listing.Headline);
        Assert.Equal([1, 2], listing.Photos.Select(photo => photo.Position));
        Assert.All(listing.Photos, photo => Assert.Equal(ListingPhotoFormat.Webp, photo.Format));
        Assert.Equal(7, Assert.Single(listing.DailyStatistics).Views);
        Assert.Equal(Now.AddDays(7), Assert.Single(listing.Promotions).EndsAt);

        Assert.Equal([mine.ListingId], export.Favorites.Select(favorite => favorite.ListingId));
        Assert.Equal(["بحث"], export.SavedSearches.Select(search => search.Name));

        ExportedReview review = Assert.Single(export.Reviews);
        Assert.Equal(ReviewSubjectType.Contractor, review.SubjectType);
        Assert.Equal(theirs.ContractorId, review.SubjectId);

        // What others answered to the user's reviews is theirs (ADR-0256).
        ExportedReviewReply reply = Assert.Single(export.ReviewReplies);
        Assert.Equal((mine.ContractorId, $"شكراً {mine.ContractorId}"), (reply.SubjectId, reply.Text));

        ExportedContractor contractor = Assert.Single(export.Contractors);
        Assert.Equal(mine.ContractorId, contractor.Id);
        Assert.Equal(ContractorSpecialty.Plumbing, contractor.Specialty);
        Assert.Equal(3, Assert.Single(contractor.DailyStatistics).ContactReveals);

        ExportedPaymentOrder order = Assert.Single(export.PaymentOrders);
        Assert.Equal(PaymentMethod.SyriatelCash, order.Method);
        Assert.Equal(PaymentOrderStatus.Paid, order.Status);
        Assert.Equal("REF-12345", order.PayerReference);

        Assert.Null(export.Agency);
    }

    [Fact]
    public async Task Export_includes_the_owned_agency_with_its_packages_and_projects()
    {
        string database = Guid.NewGuid().ToString();
        Guid user = Guid.NewGuid();
        Guid agencyId = Guid.NewGuid();
        Guid otherAgencyId = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketAgencies.Add(new MarketAgencyRecord
            {
                Id = agencyId,
                OwnerUserId = user,
                Version = 1,
                Name = "مكتب الشام",
                City = "دمشق",
                VerificationStatus = (int)AgencyVerificationStatus.Verified,
                RegistrationNumber = "12345",
                VerifiedAt = Now,
            });
            context.MarketAgencies.Add(new MarketAgencyRecord { Id = otherAgencyId, OwnerUserId = Guid.NewGuid(), Version = 1, Name = "مكتب آخر", City = "حلب" });
            context.MarketAgencyPackages.Add(new MarketAgencyPackageRecord { Id = Guid.NewGuid(), AgencyId = agencyId, ListingQuota = 50, CreatedAt = Now, ExpiresAt = Now.AddDays(30) });
            context.MarketAgencyPackages.Add(new MarketAgencyPackageRecord { Id = Guid.NewGuid(), AgencyId = otherAgencyId, ListingQuota = 10, CreatedAt = Now, ExpiresAt = Now.AddDays(30) });
            context.MarketOffPlanProjects.Add(Project(agencyId, "برج الياسمين"));
            context.MarketOffPlanProjects.Add(Project(otherAgencyId, "مشروع آخر"));
            await context.SaveChangesAsync();
        }

        AccountDataExport export;
        await using (PlatformDbContext context = Create(database))
            export = await new PostgreSqlAccountDataExportStore(context).ExportAsync(user, Now);

        ExportedAgency agency = Assert.IsType<ExportedAgency>(export.Agency);
        Assert.Equal(agencyId, agency.Id);
        Assert.Equal(AgencyVerificationStatus.Verified, agency.VerificationStatus);
        Assert.Equal("12345", agency.RegistrationNumber);
        Assert.Equal([50], agency.Packages.Select(package => package.ListingQuota));
        ExportedOffPlanProject project = Assert.Single(agency.Projects);
        Assert.Equal("برج الياسمين", project.Name);
        Assert.Equal(ConstructionStatus.UnderConstruction, project.ConstructionStatus);
    }

    [Fact]
    public async Task User_without_data_gets_an_empty_export()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        Guid user = Guid.NewGuid();

        AccountDataExport export = await new PostgreSqlAccountDataExportStore(context).ExportAsync(user, Now);

        Assert.Equal(user, export.UserId);
        Assert.Empty(export.EmailAccounts);
        Assert.Empty(export.Sessions);
        Assert.Empty(export.Properties);
        Assert.Empty(export.Listings);
        Assert.Empty(export.Favorites);
        Assert.Empty(export.SavedSearches);
        Assert.Empty(export.Reviews);
        Assert.Empty(export.Contractors);
        Assert.Null(export.Agency);
        Assert.Empty(export.PaymentOrders);
    }

    private static UserData Seed(PlatformDbContext context, Guid userId, string email)
    {
        Guid listingId = Guid.NewGuid();
        Guid propertyId = Guid.NewGuid();
        Guid contractorId = Guid.NewGuid();
        Guid orderId = Guid.NewGuid();

        context.EmailAccounts.Add(new EmailAccountRecord { Email = email, UserId = userId, CreatedAt = Now });
        context.MarketReviewEmailStops.Add(new MarketReviewEmailStopRecord { UserId = userId });
        context.MarketContactPhones.Add(new MarketContactPhoneRecord { UserId = userId, PhoneNumber = "+963911111111" });
        context.UserSessions.Add(new UserSessionRecord { Id = Guid.NewGuid(), UserId = userId, CurrentTokenHash = $"token-{userId}", CreatedAt = Now, LastRotatedAt = Now, ExpiresAt = Now.AddDays(30), Browser = SessionBrowser.Chrome, Platform = SessionPlatform.Android });
        context.MarketProperties.Add(new MarketPropertyRecord
        {
            Id = propertyId,
            OwnerUserId = userId,
            Version = 1,
            Category = (int)PropertyCategory.House,
            Governorate = (int)SyrianGovernorate.Aleppo,
            City = "حلب",
            Latitude = 33.5138,
            Longitude = 36.2765,
            LivingAreaValue = 120m,
            LivingAreaUnit = (int)AreaUnit.SquareMeter,
            Features = [(int)PropertyFeature.Elevator, (int)PropertyFeature.BalconyOrTerrace],
        });
        context.MarketListings.Add(new MarketListingRecord
        {
            Id = listingId,
            PublisherUserId = userId,
            SubjectId = propertyId,
            SubjectType = "Property",
            Status = (int)ListingStatus.Published,
            Version = 1,
            Headline = "بيت للبيع",
            FirstPublishedAt = Now,
        });
        context.MarketListingPhotos.Add(Photo(listingId, position: 2));
        context.MarketListingPhotos.Add(Photo(listingId, position: 1));
        context.MarketListingDailyStatistics.Add(new MarketListingDailyStatisticsRecord { ListingId = listingId, Day = DateOnly.FromDateTime(Now.UtcDateTime), Views = 7, ContactReveals = 2 });
        context.MarketListingPromotions.Add(new MarketListingPromotionRecord { Id = Guid.NewGuid(), ListingId = listingId, OrderId = orderId, StartsAt = Now, EndsAt = Now.AddDays(7) });
        context.MarketListingFavorites.Add(new MarketListingFavoriteRecord { UserId = userId, ListingId = listingId, CreatedAt = Now });
        context.MarketSavedSearches.Add(new MarketSavedSearchRecord { Id = Guid.NewGuid(), UserId = userId, Name = "بحث", Query = "q", CreatedAt = Now, LastSeenAt = Now });
        context.MarketContractors.Add(new MarketContractorRecord
        {
            Id = contractorId,
            OwnerUserId = userId,
            Version = 1,
            Name = "مقاول",
            Governorate = "Damascus",
            Specialty = (int)ContractorSpecialty.Plumbing,
            Phone = "+963911111111",
            CreatedAt = Now,
        });
        context.MarketPaymentOrders.Add(new MarketPaymentOrderRecord
        {
            Id = orderId,
            UserId = userId,
            Product = (int)PaymentProduct.FeaturedListing7Days,
            ListingId = listingId,
            Amount = 10m,
            Currency = "USD",
            Method = (int)PaymentMethod.SyriatelCash,
            PayerReference = "REF-12345",
            CreatedAt = Now,
            Status = (int)PaymentOrderStatus.Paid,
        });

        return new UserData(listingId, propertyId, contractorId);
    }

    /// <summary>Each user reviews the other's contractor, so the review points at another user.</summary>
    private static void AddReview(PlatformDbContext context, Guid authorUserId, Guid contractorId) =>
        context.MarketReviews.Add(new MarketReviewRecord
        {
            Id = Guid.NewGuid(),
            AuthorUserId = authorUserId,
            SubjectId = contractorId,
            SubjectType = (int)ReviewSubjectType.Contractor,
            Rating = 4,
            Comment = "عمل متقن",
            CreatedAt = Now,
            Reply = $"شكراً {contractorId}",
            RepliedAt = Now,
        });

    private static MarketListingPhotoRecord Photo(Guid listingId, int position) =>
        new()
        {
            Id = Guid.NewGuid(),
            ListingId = listingId,
            StorageKey = $"listings/{listingId:N}/{position}.webp",
            Format = (int)ListingPhotoFormat.Webp,
            SizeBytes = 1000,
            Position = position,
            UploadedAt = Now,
        };

    private static MarketOffPlanProjectRecord Project(Guid agencyId, string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            AgencyId = agencyId,
            Version = 1,
            Name = name,
            Governorate = "Damascus",
            District = "المزة",
            ConstructionStatus = (int)ConstructionStatus.UnderConstruction,
            TotalUnits = 40,
            CreatedAt = Now,
        };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);

    private sealed record UserData(Guid ListingId, Guid PropertyId, Guid ContractorId);
}
