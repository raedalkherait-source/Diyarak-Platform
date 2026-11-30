using Diyarak.Market.Application.SavedSearches;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedSavedSearchTests
{
    private static readonly DateTimeOffset Now = new(2025, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MaximumSearches_is_20()
    {
        Assert.Equal(20, SavedSearchErrors.MaximumSearches);
    }

    [Fact]
    public void MaximumNameLength_is_80()
    {
        Assert.Equal(80, SavedSearchErrors.MaximumNameLength);
    }

    [Fact]
    public void MaximumQueryLength_is_1000()
    {
        Assert.Equal(1000, SavedSearchErrors.MaximumQueryLength);
    }

    [Fact]
    public void NewListingCountCap_is_99()
    {
        Assert.Equal(99, SavedSearchErrors.NewListingCountCap);
    }

    [Fact]
    public void MinimumInterval_is_20_hours()
    {
        Assert.Equal(TimeSpan.FromHours(20), SendSavedSearchAlertsUseCase.MinimumInterval);
    }

    [Fact]
    public void AlertSince_uses_LastSeenAt_when_no_alert()
    {
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now);
        Assert.Equal(Now, search.AlertSince);
    }

    [Fact]
    public void AlertSince_uses_LastSeenAt_when_alert_is_before_seen()
    {
        DateTimeOffset alertedAt = Now.AddHours(-1);
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now, true, alertedAt);
        Assert.Equal(Now, search.AlertSince);
    }

    [Fact]
    public void AlertSince_uses_LastAlertedAt_when_alert_is_after_seen()
    {
        DateTimeOffset alertedAt = Now.AddHours(1);
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now, true, alertedAt);
        Assert.Equal(alertedAt, search.AlertSince);
    }

    [Fact]
    public void AlertSince_uses_LastSeenAt_when_alert_equals_seen()
    {
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now, true, Now);
        Assert.Equal(Now, search.AlertSince);
    }

    [Fact]
    public void Alerts_default_to_disabled()
    {
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now);
        Assert.False(search.AlertsEnabled);
        Assert.Null(search.LastAlertedAt);
    }

    [Fact]
    public void SavedSearchSummary_preserves_fields()
    {
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now);
        var summary = new SavedSearchSummary(search, 42, false);
        Assert.Equal(search, summary.Search);
        Assert.Equal(42, summary.NewListingCount);
        Assert.False(summary.NewListingCountCapped);
    }

    [Fact]
    public void SavedSearchSummary_capped()
    {
        var search = new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "test", "q=1", Now, Now);
        var summary = new SavedSearchSummary(search, 99, true);
        Assert.True(summary.NewListingCountCapped);
    }

    [Fact]
    public void SavedSearchAlertRun_preserves_fields()
    {
        var run = new SavedSearchAlertRun(50, 10);
        Assert.Equal(50, run.UsersChecked);
        Assert.Equal(10, run.AlertsSent);
    }

    [Fact]
    public void Error_codes_are_distinct()
    {
        string[] codes =
        [
            SavedSearchErrors.InvalidRequest.Code,
            SavedSearchErrors.NotFound.Code,
            SavedSearchErrors.LimitReached.Code,
            SavedSearchErrors.Duplicate.Code,
        ];
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }
}
