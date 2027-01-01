using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Application.SupportMessages;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class ModerationEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static value => (byte)value).ToArray());

    private static readonly Guid ModeratorId = Guid.Parse("10000000-0000-0000-0000-00000000000a");
    private static readonly Guid PublisherId = Guid.Parse("10000000-0000-0000-0000-00000000000b");
    private const string ModeratorEmail = "u963911000111@example.test";
    private static readonly Guid AddedModeratorId = Guid.Parse("10000000-0000-0000-0000-00000000000c");
    private const string AddedModeratorEmail = "u963933000333@example.test";

    [Fact]
    public async Task Only_configured_moderators_can_open_the_queue()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/queue")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/queue")).StatusCode);

        HttpResponseMessage allowed = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/queue");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("no-store", allowed.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task No_configured_moderators_means_nobody_is_a_moderator()
    {
        using var factory = new TestApiFactory([]);

        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/queue")).StatusCode);
    }

    [Fact]
    public async Task Moderators_alone_read_how_much_waits()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/waiting")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/waiting")).StatusCode);
        Assert.Equal("""{"count":3}""", await factory.ClientFor(ModeratorId).GetStringAsync("/api/moderation/waiting"));
    }

    [Fact]
    public async Task Access_answers_moderators_only_and_tells_administrators_apart()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/access")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/access")).StatusCode);

        HttpResponseMessage allowed = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/access");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("no-store", allowed.Headers.CacheControl?.ToString());
        Assert.True((await allowed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("administrator").GetBoolean());

        await factory.Moderators.TryAddAsync(new Moderator(AddedModeratorId, DateTimeOffset.UtcNow, ModeratorId));
        HttpResponseMessage added = await factory.ClientFor(AddedModeratorId).GetAsync("/api/moderation/access");
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        Assert.False((await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("administrator").GetBoolean());

        using var nobody = new TestApiFactory([]);
        Assert.Equal(HttpStatusCode.Forbidden, (await nobody.ClientFor(ModeratorId).GetAsync("/api/moderation/access")).StatusCode);
    }

    [Fact]
    public async Task System_status_is_for_moderators_and_names_the_problems()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        BackgroundWorkRuns runs = factory.Services.GetRequiredService<BackgroundWorkRuns>();
        // A name that no worker has, so that none of them clears it with a run that succeeds.
        for (int i = 0; i < GetSystemStatusUseCase.MinimumWorkFailures; i++)
            runs.Failed("Test");

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/system")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/system")).StatusCode);

        HttpResponseMessage allowed = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/system");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("no-store", allowed.Headers.CacheControl?.ToString());
        JsonElement status = await allowed.Content.ReadFromJsonAsync<JsonElement>();
        // The disk is the real one of the machine that runs the test, so it may be full.
        Assert.Equal(
            ["SignInCodesFailing", "SignInCodesUnused", "SignInCodesWasted", "NewAddressesPaused", "DatabaseBackupLate", "PhotoBackupMissing", "BackupUntested", "UpdateLate", "SiteMonitorStopped", "BackgroundWorkFailing", "PhotoFilesStuck"],
            status.GetProperty("problems").EnumerateArray().Select(problem => problem.GetString()!).Where(problem => problem != "DiskAlmostFull"));
        Assert.Equal(StubSystemStatusStore.BackupAt, status.GetProperty("databaseBackupAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("photoBackupAt").ValueKind);
        Assert.Equal(StubSystemStatusStore.BackupAt, status.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(StubSystemStatusStore.BackupAt, status.GetProperty("monitoredAt").GetDateTimeOffset());
        Assert.Equal(StubSystemStatusStore.BackupAt, status.GetProperty("backupTestedAt").GetDateTimeOffset());
        JsonElement failing = Assert.Single(status.GetProperty("failingWork").EnumerateArray(), work => work.GetProperty("name").GetString() == "Test");
        Assert.Equal(3, failing.GetProperty("failures").GetInt32());
        Assert.InRange(status.GetProperty("freeBytes").GetInt64(), 0, status.GetProperty("totalBytes").GetInt64());
        Assert.Equal(2, status.GetProperty("stuckPhotoFiles").GetInt32());
        Assert.Equal((100, 100), (status.GetProperty("unusedNewAddressCodes").GetInt32(), status.GetProperty("unusedNewAddressCodesLastHour").GetInt32()));
        Assert.Equal((3, 7), (status.GetProperty("failedCodeEmails").GetInt32(), status.GetProperty("unusedCodeEmails").GetInt32()));
    }

    [Fact]
    public async Task Report_then_suspend_hides_listing_and_reinstate_restores_it()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        HttpClient anonymous = factory.CreateClient();
        HttpClient moderator = factory.ClientFor(ModeratorId);

        HttpResponseMessage reported = await anonymous.PostAsJsonAsync(
            $"/api/market/public/listings/{listing.Id}/reports",
            new { reason = "FraudOrScam", comment = "يطلب دفعة مقدمة قبل المعاينة" });
        Assert.Equal(HttpStatusCode.Accepted, reported.StatusCode);

        using (JsonDocument queue = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/queue")))
        {
            JsonElement item = Assert.Single(queue.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(listing.Id, item.GetProperty("listing").GetProperty("listingId").GetGuid());
            Assert.Equal("FraudOrScam", Assert.Single(item.GetProperty("openReports").EnumerateArray()).GetProperty("reason").GetString());
        }

        HttpResponseMessage suspended = await moderator.PostAsJsonAsync(
            $"/api/moderation/listings/{listing.Id}/suspend",
            new { note = "احتيال: طلب دفعة مقدمة" });
        Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/market/public/listings/{listing.Id}")).StatusCode);

        using (JsonDocument queue = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/queue")))
            Assert.Empty(queue.RootElement.GetProperty("items").EnumerateArray());

        using (JsonDocument list = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/suspended")))
            Assert.Equal("احتيال: طلب دفعة مقدمة", Assert.Single(list.RootElement.GetProperty("items").EnumerateArray()).GetProperty("moderationNote").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync($"/api/moderation/listings/{listing.Id}/reinstate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/api/market/public/listings/{listing.Id}")).StatusCode);
    }

    [Fact]
    public async Task Featured_time_lost_to_a_suspension_is_shown_and_given_back_when_a_moderator_says_so()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        HttpClient moderator = factory.ClientFor(ModeratorId);
        var promotions = (InMemoryPromotions)factory.Services.GetRequiredService<Diyarak.Market.Application.Payments.IListingPromotionStore>();
        promotions.Passed = TimeSpan.FromHours(73.5);
        string path = $"/api/moderation/listings/{listing.Id}";
        Assert.Equal(0, await HoursAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"{path}/suspend", new { note = "خطأ" })).StatusCode);

        Assert.Equal(73, await HoursAsync());
        // Without a body, as the previous release of the portal sends it, and with an empty one.
        Assert.Equal(HttpStatusCode.Conflict, (await moderator.PostAsync($"{path}/reinstate", null)).StatusCode);
        HttpResponseMessage undecided = await moderator.PostAsJsonAsync($"{path}/reinstate", new { });
        Assert.Equal(HttpStatusCode.Conflict, undecided.StatusCode);
        Assert.Contains("market.moderation.featured_time_undecided", await undecided.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"{path}/reinstate", new { returnFeaturedTime = true })).StatusCode);
        Assert.Equal(TimeSpan.FromHours(73.5), promotions.GivenBack);
        Assert.Equal(0, await HoursAsync());

        async Task<int> HoursAsync()
        {
            using JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync(path));
            return detail.RootElement.GetProperty("featuredHoursPassed").GetInt32();
        }
    }

    [Fact]
    public async Task Owners_read_the_latest_decision_about_each_of_their_things()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        var owner = Guid.NewGuid();
        Guid listing = Guid.NewGuid(), agency = Guid.NewGuid();
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        var news = (InMemoryDecisionNews)factory.Services.GetRequiredService<IDecisionNewsQuery>();
        news.ByOwner[owner] =
        [
            Item(ModerationLogAction.ListingReinstated, listing, "featuredHoursReturned=73"),
            Item(ModerationLogAction.ListingSuspended, listing, "resolvedReports=1"),
            Item(ModerationLogAction.AgencyPackageAssigned, agency, "packageId=x; listingQuota=20"),
            Item(ModerationLogAction.AgencyVerified, agency, null),
            Item(ModerationLogAction.AgencyRejected, agency, null),
        ];

        using JsonDocument body = JsonDocument.Parse(await factory.ClientFor(owner).GetStringAsync("/api/market/decisions/news"));
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(["listingReinstated", "agencyPackageAssigned", "agencyVerified"], items.Select(item => item.GetProperty("action").GetString()!));
        Assert.Equal(73, items[0].GetProperty("featuredHoursReturned").GetInt32());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("featuredHoursReturned").ValueKind);
        Assert.Equal(["id", "action", "pageId", "name", "at", "featuredHoursReturned"], items[0].EnumerateObject().Select(property => property.Name));

        Assert.Equal("""{"items":[]}""", await factory.ClientFor(Guid.NewGuid()).GetStringAsync("/api/market/decisions/news"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/market/decisions/news")).StatusCode);

        DecisionNewsItem Item(ModerationLogAction action, Guid subject, string? details) =>
            new(Guid.NewGuid(), action, subject, subject, "شقة", now, details);
    }

    [Fact]
    public async Task Moderators_see_what_changed_after_publication_and_accept_what_they_saw()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        var at = new DateTimeOffset(2026, 12, 27, 9, 30, 15, TimeSpan.Zero).AddTicks(1234560);
        factory.Changes.Items[listing.Id] = new(listing.Id, ListingChange.Headline | ListingChange.Photos, "قديم", at.AddHours(-1), at);
        HttpClient moderator = factory.ClientFor(ModeratorId);
        string path = $"/api/moderation/listings/{listing.Id}/accept-changes";

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/changed")).StatusCode);
        using JsonDocument list = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/changed"));
        JsonElement changes = Assert.Single(list.RootElement.GetProperty("items").EnumerateArray()).GetProperty("changes");
        Assert.Equal(["Headline", "Photos"], changes.GetProperty("what").EnumerateArray().Select(what => what.GetString()));
        Assert.Equal("قديم", changes.GetProperty("previousHeadline").GetString());
        using JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync($"/api/moderation/listings/{listing.Id}"));
        Assert.Equal(changes.GetRawText(), detail.RootElement.GetProperty("changes").GetRawText());

        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync(path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await moderator.PostAsJsonAsync(path, new { lastAt = at.AddSeconds(-1) })).StatusCode);

        // The time goes back as the text that came.
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync(path, new { lastAt = changes.GetProperty("lastAt").GetString() })).StatusCode);
        Assert.Empty(factory.Changes.Items);
    }

    [Fact]
    public async Task Moderators_review_a_suspended_listing_with_its_property_photos_and_history()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        ListingPhoto second = factory.AddPhoto(listing.Id, position: 1);
        ListingPhoto first = factory.AddPhoto(listing.Id, position: 0);
        HttpClient moderator = factory.ClientFor(ModeratorId);

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{listing.Id}/suspend", new { note = "صور مضللة" })).StatusCode);

        using (JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync($"/api/moderation/listings/{listing.Id}")))
        {
            JsonElement root = detail.RootElement;
            Assert.Equal("Suspended", root.GetProperty("listing").GetProperty("status").GetString());
            Assert.Equal("Apartment", root.GetProperty("property").GetProperty("category").GetString());
            Assert.Equal("Damascus", root.GetProperty("property").GetProperty("address").GetProperty("city").GetString());
            Assert.Equal(
                [first.Id, second.Id],
                [.. root.GetProperty("photos").EnumerateArray().Select(photo => photo.GetProperty("photoId").GetGuid())]);
            Assert.Equal(
                $"/api/moderation/listings/{listing.Id}/photos/{first.Id}/content",
                root.GetProperty("photos")[0].GetProperty("url").GetString());
            JsonElement decision = Assert.Single(root.GetProperty("history").EnumerateArray());
            Assert.Equal("listingSuspended", decision.GetProperty("action").GetString());
            Assert.Equal("صور مضللة", decision.GetProperty("note").GetString());
            Assert.Equal(ModeratorEmail, decision.GetProperty("moderatorEmail").GetString());
        }

        // The photo of a suspended listing is hidden from the public but open to moderators.
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/market/public/listings/{listing.Id}/photos/{first.Id}/content")).StatusCode);
        HttpResponseMessage photo = await moderator.GetAsync($"/api/moderation/listings/{listing.Id}/photos/{first.Id}/content");
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", photo.Headers.CacheControl?.ToString());
        Assert.Equal(TestApiFactory.PhotoBytes, await photo.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Only_moderators_can_open_a_listing_review_or_its_photos()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: false);
        ListingPhoto photo = factory.AddPhoto(listing.Id, position: 0);
        string detailPath = $"/api/moderation/listings/{listing.Id}";
        string photoPath = $"{detailPath}/photos/{photo.Id}/content";

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(detailPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(photoPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync(detailPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync(photoPath)).StatusCode);

        HttpClient moderator = factory.ClientFor(ModeratorId);
        Assert.Equal(HttpStatusCode.OK, (await moderator.GetAsync(photoPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync($"{detailPath}/photos/{Guid.NewGuid()}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync($"/api/moderation/listings/{Guid.NewGuid()}/photos/{photo.Id}/content")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.GetAsync($"{detailPath}/photos/not-a-guid/content")).StatusCode);
    }

    [Fact]
    public async Task Invalid_reports_are_rejected()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing draft = factory.AddListing(publish: false);
        MarketListing published = factory.AddListing(publish: true);
        HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/market/public/listings/{draft.Id}/reports", new { reason = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/market/public/listings/{published.Id}/reports", new { reason = "Ugly" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/market/public/listings/{published.Id}/reports", new { reason = "Other", comment = new string('x', 501) })).StatusCode);
    }

    [Fact]
    public async Task Owner_asks_for_a_review_and_the_moderator_keeps_the_listing_suspended_with_a_new_note()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        MarketListing other = factory.AddListing(publish: true);
        HttpClient owner = factory.ClientFor(PublisherId);
        HttpClient moderator = factory.ClientFor(ModeratorId);
        string request = $"/api/market/listings/{listing.Id}/review-request";

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsync(request, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsync(request, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{listing.Id}/suspend", new { note = "صور مضللة" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{other.Id}/suspend", new { note = "مكرر" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsync(request, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync("/api/market/listings/not-a-guid/review-request", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsync(request, null)).StatusCode);

        using (JsonDocument mine = JsonDocument.Parse(await owner.GetStringAsync($"/api/market/listings/{listing.Id}")))
            Assert.Equal(listing.ReviewRequestedAt, mine.RootElement.GetProperty("reviewRequestedAt").GetDateTimeOffset());

        using (JsonDocument list = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/suspended")))
        {
            JsonElement[] items = [.. list.RootElement.GetProperty("items").EnumerateArray()];
            JsonElement requested = items.Single(item => item.GetProperty("listingId").GetGuid() == listing.Id);
            Assert.Equal(listing.ReviewRequestedAt, requested.GetProperty("reviewRequestedAt").GetDateTimeOffset());
            Assert.Equal(JsonValueKind.Null, items.Single(item => item.GetProperty("listingId").GetGuid() == other.Id).GetProperty("reviewRequestedAt").ValueKind);
        }

        string keep = $"/api/moderation/listings/{listing.Id}/keep-suspended";
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync(keep, new { note = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync(keep, new { note = " " })).StatusCode);
        Assert.NotNull(listing.ReviewRequestedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync(keep, new { note = "الصورة الثانية لعقار آخر" })).StatusCode);

        using (JsonDocument mine = JsonDocument.Parse(await owner.GetStringAsync($"/api/market/listings/{listing.Id}")))
        {
            Assert.Equal("Suspended", mine.RootElement.GetProperty("status").GetString());
            Assert.Equal("الصورة الثانية لعقار آخر", mine.RootElement.GetProperty("moderationNote").GetString());
            Assert.Equal(JsonValueKind.Null, mine.RootElement.GetProperty("reviewRequestedAt").ValueKind);
        }

        using (JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync($"/api/moderation/listings/{listing.Id}")))
            Assert.Equal(
                ["listingKeptSuspended", "listingSuspended"],
                detail.RootElement.GetProperty("history").EnumerateArray().Select(entry => entry.GetProperty("action").GetString()).Order(StringComparer.Ordinal));

        // Each decision is recorded for the owner's notice; the review request is not a decision.
        Assert.Equal(
            [(listing.Id, OwnerNoticeKind.ListingSuspended), (other.Id, OwnerNoticeKind.ListingSuspended), (listing.Id, OwnerNoticeKind.ListingKeptSuspended)],
            factory.Notices.Decisions);
    }

    [Fact]
    public async Task Moderators_approve_or_reject_listings_waiting_for_review_before_publication()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing approved = factory.AddListing(publish: false);
        MarketListing rejected = factory.AddListing(publish: false);
        MarketListing published = factory.AddListing(publish: true);
        DateTimeOffset submittedAt = DateTimeOffset.UtcNow.AddHours(-1);
        approved.SubmitForReview(submittedAt);
        rejected.SubmitForReview(submittedAt.AddMinutes(5));
        HttpClient owner = factory.ClientFor(PublisherId);
        HttpClient moderator = factory.ClientFor(ModeratorId);

        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/moderation/pending")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync($"/api/moderation/listings/{approved.Id}/approve", null)).StatusCode);

        using (JsonDocument list = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/pending")))
        {
            JsonElement[] items = [.. list.RootElement.GetProperty("items").EnumerateArray()];
            Assert.Equal(new[] { approved.Id, rejected.Id }.Order(), items.Select(item => item.GetProperty("listingId").GetGuid()).Order());
            Assert.All(items, item => Assert.Equal("PendingReview", item.GetProperty("status").GetString()));
            Assert.Equal(submittedAt, items.Single(item => item.GetProperty("listingId").GetGuid() == approved.Id).GetProperty("reviewRequestedAt").GetDateTimeOffset());
        }

        // A waiting listing is not public, and its publisher cannot pause or close it.
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/market/public/listings/{approved.Id}")).StatusCode);

        string reject = $"/api/moderation/listings/{rejected.Id}/reject";
        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync(reject, new { note = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await moderator.PostAsync($"/api/moderation/listings/{published.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{published.Id}/reject", new { note = "x" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync($"/api/moderation/listings/{approved.Id}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync(reject, new { note = "الصور لعقار آخر" })).StatusCode);

        Assert.Equal(ListingStatus.Published, approved.Status);
        Assert.NotNull(approved.PublishedAt);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync($"/api/market/public/listings/{approved.Id}")).StatusCode);

        using (JsonDocument mine = JsonDocument.Parse(await owner.GetStringAsync($"/api/market/listings/{rejected.Id}")))
        {
            Assert.Equal("Draft", mine.RootElement.GetProperty("status").GetString());
            Assert.Equal("الصور لعقار آخر", mine.RootElement.GetProperty("moderationNote").GetString());
            Assert.Equal(JsonValueKind.Null, mine.RootElement.GetProperty("reviewRequestedAt").ValueKind);
        }

        using (JsonDocument list = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/pending")))
            Assert.Empty(list.RootElement.GetProperty("items").EnumerateArray());

        using (JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync($"/api/moderation/listings/{rejected.Id}")))
        {
            JsonElement decision = Assert.Single(detail.RootElement.GetProperty("history").EnumerateArray());
            Assert.Equal("listingRejected", decision.GetProperty("action").GetString());
            Assert.Equal("الصور لعقار آخر", decision.GetProperty("note").GetString());
        }

        using (JsonDocument detail = JsonDocument.Parse(await moderator.GetStringAsync($"/api/moderation/listings/{approved.Id}")))
            Assert.Equal("listingApproved", Assert.Single(detail.RootElement.GetProperty("history").EnumerateArray()).GetProperty("action").GetString());

        Assert.Equal(
            [(approved.Id, OwnerNoticeKind.ListingApproved), (rejected.Id, OwnerNoticeKind.ListingRejected)],
            factory.Notices.Decisions);
    }

    [Fact]
    public async Task Suspend_without_note_is_rejected()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).PostAsJsonAsync($"/api/moderation/listings/{listing.Id}/suspend", new { note = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ListingStatus.Published, listing.Status);
    }

    [Fact]
    public async Task Administrators_add_and_remove_moderators_and_access_follows_at_once()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        HttpClient administrator = factory.ClientFor(ModeratorId);
        HttpClient member = factory.ClientFor(AddedModeratorId);
        const string Moderators = "/api/moderation/moderators/";

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Moderators)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync(Moderators)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/moderation/queue")).StatusCode);

        HttpResponseMessage added = await administrator.PostAsJsonAsync(Moderators, new { email = AddedModeratorEmail });
        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);
        Assert.Equal("no-store", added.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/moderation/queue")).StatusCode);

        // Added moderators moderate but do not manage moderators.
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(Moderators)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Moderators, new { email = "u963922000222@example.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync($"{Moderators}{AddedModeratorId}")).StatusCode);

        HttpResponseMessage listed = await administrator.GetAsync(Moderators);
        Assert.Equal("no-store", listed.Headers.CacheControl?.ToString());
        JsonElement list = await listed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ModeratorEmail, Assert.Single(list.GetProperty("configured").EnumerateArray()).GetString());
        JsonElement item = Assert.Single(list.GetProperty("added").EnumerateArray());
        Assert.Equal(AddedModeratorId, item.GetProperty("userId").GetGuid());
        Assert.Equal(AddedModeratorEmail, item.GetProperty("email").GetString());

        await AssertProblemAsync(await administrator.PostAsJsonAsync(Moderators, new { email = AddedModeratorEmail }), HttpStatusCode.Conflict, "moderation.moderator.already_moderator");
        await AssertProblemAsync(await administrator.PostAsJsonAsync(Moderators, new { email = ModeratorEmail }), HttpStatusCode.Conflict, "moderation.moderator.already_moderator");
        await AssertProblemAsync(await administrator.PostAsJsonAsync(Moderators, new { email = "u963955000555@example.test" }), HttpStatusCode.NotFound, "moderation.moderator.account_not_found");
        await AssertProblemAsync(await administrator.PostAsJsonAsync(Moderators, new { email = "0933000333" }), HttpStatusCode.BadRequest, "moderation.moderator.invalid_request");

        Assert.Equal(HttpStatusCode.NoContent, (await administrator.DeleteAsync($"{Moderators}{AddedModeratorId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/moderation/queue")).StatusCode);
        await AssertProblemAsync(await administrator.DeleteAsync($"{Moderators}{AddedModeratorId}"), HttpStatusCode.NotFound, "moderation.moderator.not_found");
        await AssertProblemAsync(await administrator.DeleteAsync($"{Moderators}{ModeratorId}"), HttpStatusCode.NotFound, "moderation.moderator.not_found");
        await AssertProblemAsync(await administrator.DeleteAsync($"{Moderators}not-a-guid"), HttpStatusCode.NotFound, "moderation.moderator.not_found");
        Assert.Equal(HttpStatusCode.OK, (await administrator.GetAsync("/api/moderation/queue")).StatusCode);

        using JsonDocument log = JsonDocument.Parse(await administrator.GetStringAsync("/api/moderation/log"));
        JsonElement[] entries = [.. log.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(["moderatorRemoved", "moderatorAdded"], entries.Select(entry => entry.GetProperty("action").GetString()));
        Assert.All(entries, entry =>
        {
            Assert.Equal("moderator", entry.GetProperty("subjectType").GetString());
            Assert.Equal(AddedModeratorId, entry.GetProperty("subjectId").GetGuid());
            Assert.Equal(AddedModeratorEmail, entry.GetProperty("subjectEmail").GetString());
            Assert.Equal(ModeratorEmail, entry.GetProperty("moderatorEmail").GetString());
        });
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_moderator_stops_everything_of_an_account_and_allows_it_again()
    {
        const string publishers = "/api/moderation/publishers/";
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        factory.Stops.Accounts[PublisherId] = Account(PublisherId, "u963922000222@example.test", new PublisherListing(listing.Id, "شقة", ListingStatus.Published));
        factory.Stops.Accounts[ModeratorId] = Account(ModeratorId, ModeratorEmail);
        HttpClient moderator = factory.ClientFor(ModeratorId), owner = factory.ClientFor(PublisherId);

        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync($"{publishers}{PublisherId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync($"{publishers}{PublisherId}/allow", null)).StatusCode);
        JsonElement seen = await moderator.GetFromJsonAsync<JsonElement>($"{publishers}{PublisherId}");
        Assert.Equal(1, seen.GetProperty("listingCounts").GetProperty("Published").GetInt32());
        Assert.Equal(("Published", JsonValueKind.Null), (seen.GetProperty("listings")[0].GetProperty("status").GetString(), seen.GetProperty("stop").ValueKind));
        Assert.Equal(JsonValueKind.Null, (await owner.GetFromJsonAsync<JsonElement>("/api/market/quota")).GetProperty("publishingStop").ValueKind);

        await AssertProblemAsync(await moderator.PostAsJsonAsync($"{publishers}{PublisherId}/stop", new { note = " " }), HttpStatusCode.BadRequest, "moderation.publishing.invalid_request");
        await AssertProblemAsync(await moderator.PostAsJsonAsync($"{publishers}{ModeratorId}/stop", new { note = "احتيال" }), HttpStatusCode.Conflict, "moderation.publishing.moderator");
        await AssertProblemAsync(await moderator.PostAsJsonAsync($"{publishers}{Guid.NewGuid()}/stop", new { note = "احتيال" }), HttpStatusCode.NotFound, "moderation.publishing.account_not_found");
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"{publishers}{PublisherId}/stop", new { note = "احتيال" })).StatusCode);

        Assert.Equal((ListingStatus.Suspended, "احتيال"), (listing.Status, listing.ModerationNote));
        Assert.Equal("احتيال", (await owner.GetFromJsonAsync<JsonElement>("/api/market/quota")).GetProperty("publishingStop").GetProperty("reason").GetString());
        Assert.Contains(PublisherId.ToString(), await moderator.GetStringAsync($"{publishers}stopped"), StringComparison.Ordinal);
        await AssertProblemAsync(await moderator.PostAsync($"/api/moderation/listings/{listing.Id}/reinstate", null), HttpStatusCode.Conflict, "moderation.publishing.owner_stopped");

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync($"{publishers}{PublisherId}/allow", null)).StatusCode);
        await AssertProblemAsync(await moderator.PostAsync($"{publishers}{PublisherId}/allow", null), HttpStatusCode.NotFound, "moderation.publishing.not_stopped");
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync($"/api/moderation/listings/{listing.Id}/reinstate", null)).StatusCode);

        // Or the stop was a mistake (ADR-0321).
        factory.Stops.Stops[PublisherId] = new PublishingStop(PublisherId, DateTimeOffset.UtcNow, "احتيال");
        Assert.Equal(0, (await moderator.GetFromJsonAsync<JsonElement>($"{publishers}{PublisherId}")).GetProperty("restorable").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"{publishers}{PublisherId}/allow", new { restore = true })).StatusCode);
        Assert.Empty(factory.Stops.Stops);

        // Somebody with the number of a stopped account is looked at, and then is somebody else (ADR-0311).
        factory.Stops.Stops[PublisherId] = new PublishingStop(PublisherId, DateTimeOffset.UtcNow, "احتيال");
        factory.Stops.WithStoppedNumber.Add(AddedModeratorId);
        HttpClient other = factory.ClientFor(AddedModeratorId);
        const string reviewed = "/api/market/listings/review-before-publication";
        Assert.True((await other.GetFromJsonAsync<JsonElement>(reviewed)).GetProperty("required").GetBoolean());
        JsonElement reused = Assert.Single((await moderator.GetFromJsonAsync<JsonElement>($"{publishers}stopped")).GetProperty("reusedNumbers").EnumerateArray());
        Assert.Equal((AddedModeratorId, PublisherId), (reused.GetProperty("userId").GetGuid(), reused.GetProperty("stoppedUserId").GetGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"{publishers}{AddedModeratorId}/clear-number", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync($"{publishers}{AddedModeratorId}/clear-number", null)).StatusCode);
        await AssertProblemAsync(await moderator.PostAsync($"{publishers}{AddedModeratorId}/clear-number", null), HttpStatusCode.NotFound, "moderation.publishing.no_stopped_number");
        Assert.False((await other.GetFromJsonAsync<JsonElement>(reviewed)).GetProperty("required").GetBoolean());

        static PublisherAccount Account(Guid user, string email, params PublisherListing[] listings) =>
            new(user, EmailAddress.Create(email), DateTimeOffset.UtcNow, new Dictionary<ListingStatus, int> { [ListingStatus.Published] = listings.Length }, listings, null, null, null, 0, 0, [], []);
    }

    [Fact]
    public async Task Only_administrators_let_another_number_open_an_account()
    {
        const string transfers = "/api/moderation/transfers/";
        using var factory = new TestApiFactory([ModeratorEmail]);
        await factory.Moderators.TryAddAsync(new Moderator(AddedModeratorId, DateTimeOffset.UtcNow, ModeratorId));
        var request = new { oldEmail = "u963922000222@example.test", newEmail = "u963955270270@example.test", reason = "Called back and knew the listings" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(transfers)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(AddedModeratorId).PostAsJsonAsync(transfers, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).DeleteAsync($"{transfers}{PublisherId}")).StatusCode);

        HttpClient administrator = factory.ClientFor(ModeratorId);
        Assert.Equal(HttpStatusCode.NoContent, (await administrator.PostAsJsonAsync(transfers, request)).StatusCode);
        Assert.Contains("u963955270270@example.test", await administrator.GetStringAsync(transfers), StringComparison.Ordinal);
        await AssertProblemAsync(await administrator.PostAsJsonAsync(transfers, request), HttpStatusCode.Conflict, "moderation.transfer.already_started");
        Assert.Equal(HttpStatusCode.NoContent, (await administrator.DeleteAsync($"{transfers}{PublisherId}")).StatusCode);
        await AssertProblemAsync(await administrator.DeleteAsync($"{transfers}{PublisherId}"), HttpStatusCode.NotFound, "moderation.transfer.not_found");
    }

    [Fact]
    public async Task Decisions_are_recorded_in_the_moderation_log_only_moderators_can_read()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        MarketListing listing = factory.AddListing(publish: true);
        HttpClient moderator = factory.ClientFor(ModeratorId);

        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{listing.Id}/suspend", new { note = "صور مضللة" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync($"/api/moderation/listings/{listing.Id}/suspend", new { note = "" })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/log")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/log")).StatusCode);

        HttpResponseMessage response = await moderator.GetAsync("/api/moderation/log");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        using JsonDocument log = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, log.RootElement.GetProperty("page").GetInt32());
        Assert.False(log.RootElement.GetProperty("hasMore").GetBoolean());
        JsonElement entry = Assert.Single(log.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("listingSuspended", entry.GetProperty("action").GetString());
        Assert.Equal("listing", entry.GetProperty("subjectType").GetString());
        Assert.Equal(listing.Id, entry.GetProperty("subjectId").GetGuid());
        Assert.Equal(ModeratorEmail, entry.GetProperty("moderatorEmail").GetString());
        Assert.Equal("صور مضللة", entry.GetProperty("note").GetString());
        Assert.Equal("resolvedReports=0", entry.GetProperty("details").GetString());
        Assert.False(entry.TryGetProperty("moderatorUserId", out _));
    }

    [Fact]
    public async Task Unusual_prices_are_for_moderators_only()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        factory.UnusualPrices.Items.Add(new UnusualPrice(
            Guid.NewGuid(), "شقة", TransactionIntent.Rent, ListingPrice.Known(new Money(1_200m, Currency.Create("USD")), RentPeriod.Year),
            DateTimeOffset.UnixEpoch, 1m, 8.5m, 4, Diyarak.Market.Property.SyrianGovernorate.Damascus, "المزة"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/unusual-prices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/unusual-prices")).StatusCode);

        using JsonDocument answer = JsonDocument.Parse(await factory.ClientFor(ModeratorId).GetStringAsync("/api/moderation/unusual-prices"));
        JsonElement item = Assert.Single(answer.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(1_200m, item.GetProperty("price").GetProperty("amount").GetDecimal());
        Assert.Equal("Year", item.GetProperty("price").GetProperty("rentPeriod").GetString());
        Assert.Equal((1m, 8.5m), (item.GetProperty("pricePerSquareMeter").GetDecimal(), item.GetProperty("medianPricePerSquareMeter").GetDecimal()));
        Assert.Equal(("Damascus", "المزة"), (item.GetProperty("governorate").GetString(), item.GetProperty("district").GetString()));

        // A moderator leaves the price as it was shown (ADR-0272).
        string accept = $"/api/moderation/unusual-prices/{item.GetProperty("listingId").GetGuid()}/accept";
        var shown = new { transactionIntent = "Rent", currency = "USD", pricePerSquareMeter = 1m };
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).PostAsJsonAsync(accept, shown)).StatusCode);
        await AssertProblemAsync(await factory.ClientFor(ModeratorId).PostAsJsonAsync(accept, shown with { currency = "?" }), HttpStatusCode.BadRequest, "market.moderation.invalid_request");
        await AssertProblemAsync(
            await factory.ClientFor(ModeratorId).PostAsJsonAsync($"/api/moderation/unusual-prices/{Guid.NewGuid()}/accept", shown), HttpStatusCode.NotFound, "market.moderation.listing_not_found");
        Assert.Equal(HttpStatusCode.NoContent, (await factory.ClientFor(ModeratorId).PostAsJsonAsync(accept, shown)).StatusCode);
        Assert.Equal(new AcceptedPrice(TransactionIntent.Rent, Currency.Create("USD"), 1m), Assert.Single(factory.UnusualPrices.Accepted));
        Assert.Equal(ModerationLogAction.UnusualPriceAccepted, Assert.Single(factory.Log.Entries).Action);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("201")]
    [InlineData("abc")]
    [InlineData("-1")]
    public async Task Moderation_log_rejects_invalid_pages(string page)
    {
        using var factory = new TestApiFactory([ModeratorEmail]);

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync($"/api/moderation/log?page={page}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_visitor_writes_and_a_moderator_reads_and_closes_the_message()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        HttpClient visitor = factory.CreateClient();
        var message = new { topic = "Support", name = "سامر", contact = "0912345678", text = "لا يصلني الرمز" };

        Assert.Equal(HttpStatusCode.Accepted, (await visitor.PostAsJsonAsync("/api/market/public/messages", message)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync("/api/market/public/messages", message with { topic = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync("/api/market/public/messages", message with { topic = "9" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync("/api/market/public/messages", new { topic = "Support" })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/moderation/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).GetAsync("/api/moderation/messages")).StatusCode);

        HttpClient moderator = factory.ClientFor(ModeratorId);
        HttpResponseMessage listed = await moderator.GetAsync("/api/moderation/messages");
        Assert.Equal("no-store", listed.Headers.CacheControl?.ToString());
        JsonElement item = Assert.Single((await listed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray());
        Assert.Equal(("Support", "سامر", "0912345678", "لا يصلني الرمز"), (
            item.GetProperty("topic").GetString(), item.GetProperty("name").GetString(), item.GetProperty("contact").GetString(), item.GetProperty("text").GetString()));

        string close = $"/api/moderation/messages/{item.GetProperty("messageId").GetGuid()}/close";
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(PublisherId).PostAsync(close, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await moderator.PostAsync(close, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsync(close, null)).StatusCode);
        Assert.Empty(factory.Messages.Items);
    }

    [Fact]
    public async Task One_client_can_leave_only_so_many_messages()
    {
        using var factory = new TestApiFactory([ModeratorEmail]);
        HttpClient visitor = factory.CreateClient();
        var answers = new List<HttpStatusCode>();
        for (int i = 0; i < 21; i++)
            answers.Add((await visitor.PostAsJsonAsync("/api/market/public/messages", new { topic = "Inquiry", name = "س", contact = "a@example.com", text = $"{i}" })).StatusCode);

        Assert.All(answers[..20], answer => Assert.Equal(HttpStatusCode.Accepted, answer));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[20]);
    }

    [Fact]
    public void Invalid_moderator_email_configuration_fails_at_startup()
    {
        using var factory = new TestApiFactory(["0911000111"]);

        Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());
    }

    private sealed class TestApiFactory(string[] moderatorEmails) : TestApiFactoryBase
    {
        private readonly InMemoryListings _listings = new();
        public InMemoryChanges Changes { get; } = new();
        public InMemoryMessages Messages { get; } = new();
        public InMemoryUnusualPrices UnusualPrices { get; } = new();
        private readonly InMemoryReports _reports = new();
        private readonly InMemoryPhotos _photos = new();

        public static byte[] PhotoBytes { get; } = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        public InMemoryModerationLog Log { get; } = new()
        {
            Emails = new Dictionary<Guid, string> { [ModeratorId] = ModeratorEmail, [AddedModeratorId] = AddedModeratorEmail },
        };

        public InMemoryPublishingStops Stops { get; } = new();

        public InMemoryModerators Moderators { get; } = new()
        {
            Accounts = { [ModeratorEmail] = ModeratorId, [AddedModeratorEmail] = AddedModeratorId, ["u963922000222@example.test"] = PublisherId },
        };

        public RecordingOwnerNoticeOutbox Notices { get; } = new();

        public MarketListing AddListing(bool publish)
        {
            var listing = new MarketListing(
                Guid.NewGuid(),
                PublisherId,
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("Apartment"));
            listing.SetPrice(ListingPrice.OnRequest());
            if (publish)
                listing.Publish();
            _listings.Items[listing.Id] = listing;
            return listing;
        }

        public ListingPhoto AddPhoto(Guid listingId, int position)
        {
            Guid id = Guid.NewGuid();
            var photo = new ListingPhoto(
                id,
                listingId,
                ListingPhoto.CreateStorageKey(listingId, id, ListingPhotoFormat.Jpeg),
                ListingPhotoFormat.Jpeg,
                PhotoBytes.Length,
                position,
                DateTimeOffset.UnixEpoch);
            _photos.Items.Add(photo);
            return photo;
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                ["Authentication:Enabled"] = "true",
                ["Authentication:Issuer"] = Issuer,
                ["Authentication:Audience"] = Audience,
            };
            for (int i = 0; i < moderatorEmails.Length; i++)
                settings[$"Moderation:ModeratorEmails:{i}"] = moderatorEmails[i];

            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IExternalIdentityResolver>();
            services.AddSingleton<IExternalIdentityResolver>(new SubjectResolver());
            services.RemoveAll<IAccountEmailLookup>();
            services.AddSingleton<IAccountEmailLookup>(new Emails());
            services.RemoveAll<IMarketListingRepository>();
            services.AddSingleton<IMarketListingRepository>(_listings);
            services.RemoveAll<IListingChangeStore>();
            services.AddSingleton<IListingChangeStore>(Changes);
            services.RemoveAll<ISupportMessageStore>();
            services.AddSingleton<ISupportMessageStore>(Messages);
            services.RemoveAll<IUnusualPriceQuery>();
            services.AddSingleton<IUnusualPriceQuery>(UnusualPrices);
            services.RemoveAll<IAcceptedPriceStore>();
            services.AddSingleton<IAcceptedPriceStore>(UnusualPrices);
            services.RemoveAll<IListingReportRepository>();
            services.AddSingleton<IListingReportRepository>(_reports);
            services.RemoveAll<IListingModerationQuery>();
            services.AddSingleton<IListingModerationQuery>(_listings);
            services.RemoveAll<IModerationLog>();
            services.AddSingleton<IModerationLog>(Log);
            services.RemoveAll<IModeratorRepository>();
            services.AddSingleton<IModeratorRepository>(Moderators);
            services.RemoveAll<IPublishingStopStore>();
            services.AddSingleton<IPublishingStopStore>(Stops);
            services.RemoveAll<IAccountDirectory>();
            services.AddSingleton<IAccountDirectory>(Moderators);
            services.RemoveAll<IOwnerNoticeOutbox>();
            services.AddSingleton<IOwnerNoticeOutbox>(Notices);
            services.RemoveAll<IListingPhotoRepository>();
            services.AddSingleton<IListingPhotoRepository>(_photos);
            services.RemoveAll<IListingPhotoStorage>();
            services.AddSingleton<IListingPhotoStorage>(_photos);
        }
    }

    /// <summary>Photo records and their bytes; every stored key holds <see cref="TestApiFactory.PhotoBytes"/>.</summary>
    private sealed class InMemoryPhotos : IListingPhotoRepository, IListingPhotoStorage
    {
        public List<ListingPhoto> Items { get; } = [];

        public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingPhoto>>([.. Items.Where(photo => photo.ListingId == listingId)]);

        public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>>(
                listingIds.ToDictionary(id => id, id => (IReadOnlyList<ListingPhoto>)[.. Items.Where(photo => photo.ListingId == id)]));

        public Task<ListingPhoto?> FindAsync(Guid listingId, Guid photoId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(photo => photo.ListingId == listingId && photo.Id == photoId));

        public Task<bool> TryAddAsync(ListingPhoto photo, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task DeleteAsync(ListingPhoto photo, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TryReorderAsync(Guid listingId, IReadOnlyList<Guid> photoIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(Items.Any(photo => photo.StorageKey == key) ? new MemoryStream(TestApiFactory.PhotoBytes) : null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SubjectResolver : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, Guid? sessionId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.TryParse(identity.Subject, out Guid id) ? id : (Guid?)null);
    }

    private sealed class Emails : IAccountEmailLookup
    {
        public Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<EmailAddress?>(
                userId == ModeratorId ? EmailAddress.Create(ModeratorEmail)
                : userId == AddedModeratorId ? EmailAddress.Create(AddedModeratorEmail)
                : userId == PublisherId ? EmailAddress.Create("u963922000222@example.test")
                : null);
    }

    private sealed class InMemoryListings : IMarketListingRepository, IListingModerationQuery
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. Items.Values.Where(item => item.PublisherUserId == publisherUserId)]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<MarketListing>> ListByStatusAsync(ListingStatus status, int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. Items.Values.Where(item => item.Status == status).Skip(skip).Take(take)]);
    }

    private sealed class InMemoryUnusualPrices : IUnusualPriceQuery, IAcceptedPriceStore
    {
        public List<UnusualPrice> Items { get; } = [];

        public List<AcceptedPrice> Accepted { get; } = [];

        public Task<bool> AcceptAsync(Guid listingId, AcceptedPrice price, DateTimeOffset at, CancellationToken cancellationToken = default)
        {
            bool known = Items.Exists(item => item.ListingId == listingId);
            if (known)
                Accepted.Add(price);

            return Task.FromResult(known);
        }

        public Task<IReadOnlyList<UnusualPrice>> ListAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UnusualPrice>>(Items);
    }

    private sealed class InMemoryMessages : ISupportMessageStore
    {
        public List<SupportMessage> Items { get; } = [];

        public Task AddAsync(SupportMessage message, CancellationToken cancellationToken = default)
        {
            Items.Add(message);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string contact, string text, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<int> CountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<SupportMessagePage> ListAsync(int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SupportMessagePage([.. Items.Skip(skip).Take(take)], Items.Count > skip + take));

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.RemoveAll(item => item.Id == id) > 0);
    }

    private sealed class InMemoryChanges : IListingChangeStore
    {
        public Dictionary<Guid, ListingChanges> Items { get; } = [];

        public Task RecordAsync(Guid listingId, ListingChange what, string? previousHeadline, DateTimeOffset at, CancellationToken cancellationToken = default)
        {
            Items[listingId] = new(listingId, what, previousHeadline, at, at);
            return Task.CompletedTask;
        }

        public Task RecordPropertyAsync(Guid propertyId, DateTimeOffset at, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<ListingChanges?> FindAsync(Guid listingId, CancellationToken cancellationToken = default) => Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<ListingChanges>> ListPublishedAsync(int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ListingChanges>>([.. Items.Values]);

        public Task<bool> ForgetAsync(Guid listingId, DateTimeOffset? lastAt, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.TryGetValue(listingId, out ListingChanges? found) && (lastAt is null || found.LastAt <= lastAt) && Items.Remove(listingId));
    }

    private sealed class InMemoryReports : IListingReportRepository
    {
        private readonly List<ListingReport> _items = [];

        public Task AddAsync(ListingReport report, CancellationToken cancellationToken = default)
        {
            _items.Add(report);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ListingReport>> ListOpenAsync(int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingReport>>([.. _items.Where(item => item.IsOpen).Skip(skip).Take(take)]);

        public Task<IReadOnlyList<ListingReport>> ListOpenByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingReport>>([.. _items.Where(item => item.IsOpen && item.ListingId == listingId)]);

        public Task<int> CountRecentAsync(Guid listingId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Count(item => item.ListingId == listingId && item.CreatedAt >= since));

        public Task SaveResolutionsAsync(IReadOnlyCollection<ListingReport> reports, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
