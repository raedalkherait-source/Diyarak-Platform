using Diyarak.Api.ListingExpiry;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class ListingExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Expiry_is_off_by_default_and_once_on_pauses_listings_after_sixty_days()
    {
        var options = new ListingExpiryOptions();
        options.Validate(ownerNoticesEnabled: false);

        Assert.False(options.Enabled);
        Assert.Equal((60, 60, 100), (options.AfterDays, options.IntervalMinutes, options.MaximumListingsPerRun));
        Assert.Null(options.ConfirmBy(Now, null, null, Now));
        Assert.Equal(Now.AddDays(60), new ListingExpiryOptions { Enabled = true }.ConfirmBy(Now, null, null, Now));
        Assert.Null(new ListingExpiryOptions { Enabled = true }.ConfirmBy(null, null, null, Now));
    }

    [Fact]
    public void Featuring_counts_like_a_confirmation_until_it_ends_and_a_request_leaves_at_least_a_week()
    {
        var options = new ListingExpiryOptions { Enabled = true, AfterDays = 30 };

        Assert.Equal(Now.AddDays(40), options.ConfirmBy(Now, Now.AddDays(10), null, Now));
        Assert.Equal(Now.AddDays(30), options.ConfirmBy(Now, Now.AddDays(-10), null, Now));
        Assert.Equal(Now.AddDays(5), options.ConfirmBy(Now.AddDays(-29), null, Now.AddDays(-2), Now));
        Assert.Equal(Now.AddDays(7), options.ConfirmBy(Now.AddDays(-90), null, null, Now));
    }

    [Theory]
    [InlineData(13, 60, 100)]
    [InlineData(366, 60, 100)]
    [InlineData(60, 4, 100)]
    [InlineData(60, 1441, 100)]
    [InlineData(60, 60, 0)]
    [InlineData(60, 60, 1001)]
    public void Invalid_settings_are_rejected_unless_expiry_is_off(int afterDays, int intervalMinutes, int maximum)
    {
        Assert.Throws<InvalidOperationException>(() =>
            new ListingExpiryOptions { Enabled = true, AfterDays = afterDays, IntervalMinutes = intervalMinutes, MaximumListingsPerRun = maximum }.Validate(ownerNoticesEnabled: true));
        new ListingExpiryOptions { AfterDays = afterDays, IntervalMinutes = intervalMinutes, MaximumListingsPerRun = maximum }.Validate(ownerNoticesEnabled: true);
    }

    [Fact]
    public void Expiry_needs_owner_notices_so_publishers_are_asked_by_sms_before_a_pause()
    {
        new ListingExpiryOptions { Enabled = true }.Validate(ownerNoticesEnabled: true);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => new ListingExpiryOptions { Enabled = true }.Validate(ownerNoticesEnabled: false));
        Assert.Contains("OwnerNotices:Enabled", error.Message, StringComparison.Ordinal);

        Dictionary<string, string?> settings = Enabled(afterDays: 30);
        settings.Remove("OwnerNotices:Enabled");
        using var factory = new ExpiryFactory(settings);
        Assert.Contains("OwnerNotices:Enabled", Assert.Throws<InvalidOperationException>(() => factory.CreateClient()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_invalid_setting_stops_the_api_at_startup()
    {
        using var factory = new ExpiryFactory(Enabled(afterDays: 7));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("ListingExpiry:AfterDays", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_worker_pauses_listings_still_unconfirmed_a_week_after_asking_and_asks_about_the_next_ones()
    {
        MarketListing asked = CreatePublished(Now.AddDays(-31));
        asked.RequestConfirmation(Now.AddDays(-8));
        MarketListing unasked = CreatePublished(Now.AddDays(-31));
        using var factory = new ExpiryFactory(Enabled(afterDays: 30, maximum: 5), asked, unasked);
        using HttpClient client = factory.CreateClient();
        Assert.Contains(factory.Services.GetServices<IHostedService>(), service => service is ListingExpiryWorker);

        await factory.Services.GetRequiredService<ListingExpiryWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Equal([(Now.AddDays(-30), Now.AddDays(-7), 5)], factory.Stale.ExpiryCalls);
        Assert.Equal([(Now.AddDays(-23), 5)], factory.Stale.RequestCalls);
        Assert.Equal((ListingStatus.Paused, (DateTimeOffset?)Now), (asked.Status, asked.ExpiredAt));
        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)Now), (unasked.Status, unasked.ConfirmationRequestedAt));
        Assert.Equal(
            [(asked.Id, OwnerNoticeKind.ListingExpired), (unasked.Id, OwnerNoticeKind.ListingConfirmationRequested)],
            factory.Notices.Decisions);
    }

    [Fact]
    public async Task A_failed_run_is_logged_and_left_for_the_next_tick()
    {
        using var factory = new ExpiryFactory(Enabled(afterDays: 30, maximum: 5));
        factory.Stale.Fail = true;
        using HttpClient client = factory.CreateClient();

        await factory.Services.GetRequiredService<ListingExpiryWorker>().RunOnceAsync(CancellationToken.None);

        Assert.Single(factory.Stale.ExpiryCalls);
        Assert.Empty(factory.Stale.RequestCalls);
    }

    [Fact]
    public void Disabled_expiry_registers_no_worker()
    {
        using var factory = new ExpiryFactory([]);

        using HttpClient client = factory.CreateClient();

        Assert.Null(factory.Services.GetService<ListingExpiryWorker>());
        Assert.DoesNotContain(factory.Services.GetServices<IHostedService>(), service => service is ListingExpiryWorker);
    }

    private static Dictionary<string, string?> Enabled(int afterDays, int maximum = 100) => new()
    {
        ["OwnerNotices:Enabled"] = "true",
        ["OwnerNotices:PortalUrl"] = "https://diyarak.app",
        ["ListingExpiry:Enabled"] = "true",
        ["ListingExpiry:AfterDays"] = afterDays.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["ListingExpiry:MaximumListingsPerRun"] = maximum.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    private static MarketListing CreatePublished(DateTimeOffset publishedAt)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish(publishedAt);
        return listing;
    }

    /// <summary>Asked listings are due for expiry, the others for a request.</summary>
    private sealed class RecordingStaleListings(IReadOnlyList<MarketListing> listings) : IStaleListingQuery
    {
        public bool Fail { get; set; }

        public List<(DateTimeOffset Since, DateTimeOffset AskedBefore, int Take)> ExpiryCalls { get; } = [];

        public List<(DateTimeOffset Since, int Take)> RequestCalls { get; } = [];

        public Task<IReadOnlyList<Guid>> ListDueForExpiryAsync(DateTimeOffset since, DateTimeOffset askedBefore, int take, CancellationToken cancellationToken = default)
        {
            ExpiryCalls.Add((since, askedBefore, take));
            return Fail
                ? throw new InvalidOperationException("database unavailable")
                : Task.FromResult(Due(asked: true));
        }

        public Task<IReadOnlyList<Guid>> ListDueForConfirmationRequestAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default)
        {
            RequestCalls.Add((since, take));
            return Task.FromResult(Due(asked: false));
        }

        private IReadOnlyList<Guid> Due(bool asked) =>
            [.. listings
                .Where(listing => listing.Status == ListingStatus.Published && listing.ConfirmationRequestedAt is not null == asked)
                .Select(listing => listing.Id)];

        public Task<bool> WasFeaturedSinceAsync(Guid listingId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyDictionary<Guid, DateTimeOffset>> FindFeaturedUntilAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, DateTimeOffset>>(new Dictionary<Guid, DateTimeOffset>());
    }

    private sealed class ListingRepository(IReadOnlyList<MarketListing> listings) : IMarketListingRepository
    {
        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(listings.FirstOrDefault(listing => listing.Id == listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class ExpiryFactory(Dictionary<string, string?> settings, params MarketListing[] listings) : TestApiFactoryBase
    {
        public RecordingStaleListings Stale { get; } = new(listings);

        public RecordingOwnerNoticeOutbox Notices { get; } = new();

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings));
            builder.UseEnvironment(Environments.Development);
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = true;
                options.ValidateScopes = true;
            });
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IStaleListingQuery>();
            services.AddSingleton<IStaleListingQuery>(Stale);
            services.RemoveAll<IMarketListingRepository>();
            services.AddSingleton<IMarketListingRepository>(new ListingRepository(listings));
            services.RemoveAll<IOwnerNoticeOutbox>();
            services.AddSingleton<IOwnerNoticeOutbox>(Notices);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        }
    }
}
