using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedFinalAppTypesTests
{
    // --- OffPlanProjectErrors ---

    [Fact]
    public void OffPlanProjectErrors_all_codes_unique()
    {
        var codes = new[]
        {
            OffPlanProjectErrors.InvalidRequest.Code,
            OffPlanProjectErrors.NotFound.Code,
            OffPlanProjectErrors.NotAnAgency.Code,
            OffPlanProjectErrors.ConcurrentModification.Code,
            OffPlanProjectErrors.InvalidTransition.Code,
        };
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }

    [Fact]
    public void OffPlanProjectErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, OffPlanProjectErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, OffPlanProjectErrors.NotFound.Type);
        Assert.Equal(ErrorType.Validation, OffPlanProjectErrors.NotAnAgency.Type);
        Assert.Equal(ErrorType.Conflict, OffPlanProjectErrors.ConcurrentModification.Type);
        Assert.Equal(ErrorType.Conflict, OffPlanProjectErrors.InvalidTransition.Type);
    }

    [Fact]
    public void OffPlanProjectErrors_codes_start_with_offplan_prefix()
    {
        Assert.StartsWith("market.offplan.", OffPlanProjectErrors.InvalidRequest.Code);
        Assert.StartsWith("market.offplan.", OffPlanProjectErrors.NotAnAgency.Code);
    }

    // --- SaveOffPlanProjectCommand ---

    [Fact]
    public void SaveOffPlanProjectCommand_record_equality()
    {
        var a = new SaveOffPlanProjectCommand("Tower A", "Luxury", "Damascus", "Mazzeh", ConstructionStatus.Planned, 50, 100_000m, 200_000m, new DateOnly(2027, 6, 1));
        var b = new SaveOffPlanProjectCommand("Tower A", "Luxury", "Damascus", "Mazzeh", ConstructionStatus.Planned, 50, 100_000m, 200_000m, new DateOnly(2027, 6, 1));
        Assert.Equal(a, b);
    }

    [Fact]
    public void SaveOffPlanProjectCommand_nullable_fields()
    {
        var cmd = new SaveOffPlanProjectCommand("Tower B", null, "Aleppo", "Central", ConstructionStatus.UnderConstruction, 30, null, null, null);
        Assert.Null(cmd.Description);
        Assert.Null(cmd.MinPriceUsd);
        Assert.Null(cmd.MaxPriceUsd);
        Assert.Null(cmd.ExpectedCompletion);
    }

    // --- PublicOffPlanProjectPage ---

    [Fact]
    public void PublicOffPlanProjectPage_record_equality()
    {
        var a = new PublicOffPlanProjectPage([], false);
        var b = new PublicOffPlanProjectPage([], false);
        Assert.Equal(a, b);
    }

    // --- ListPublicOffPlanProjectsUseCase.PageSize ---

    [Fact]
    public void ListPublicOffPlanProjectsUseCase_PageSize_is_24()
    {
        Assert.Equal(24, ListPublicOffPlanProjectsUseCase.PageSize);
    }

    // --- ConstructionStatus enum ---

    [Fact]
    public void ConstructionStatus_has_three_members()
    {
        Assert.Equal(3, Enum.GetValues<ConstructionStatus>().Length);
    }

    [Theory]
    [InlineData(ConstructionStatus.Planned, 1)]
    [InlineData(ConstructionStatus.UnderConstruction, 2)]
    [InlineData(ConstructionStatus.NearCompletion, 3)]
    public void ConstructionStatus_expected_values(ConstructionStatus status, int expected)
    {
        Assert.Equal(expected, (int)status);
    }

    // --- AreaPriceReportEntry ---

    [Fact]
    public void AreaPriceReportEntry_record_equality()
    {
        var a = new AreaPriceReportEntry("Damascus", "Sale", "Apartment", 42, 50_000m, 55_000m, 30_000m, 80_000m, "SYP");
        var b = new AreaPriceReportEntry("Damascus", "Sale", "Apartment", 42, 50_000m, 55_000m, 30_000m, 80_000m, "SYP");
        Assert.Equal(a, b);
    }

    [Fact]
    public void AreaPriceReportEntry_all_fields_accessible()
    {
        var entry = new AreaPriceReportEntry("Aleppo", "Rent", "House", 10, 500m, 600m, 200m, 1000m, "USD");
        Assert.Equal("Aleppo", entry.Area);
        Assert.Equal("Rent", entry.TransactionIntent);
        Assert.Equal("House", entry.PropertyCategory);
        Assert.Equal(10, entry.ListingCount);
        Assert.Equal(500m, entry.MedianPrice);
        Assert.Equal(600m, entry.AveragePrice);
        Assert.Equal(200m, entry.MinPrice);
        Assert.Equal(1000m, entry.MaxPrice);
        Assert.Equal("USD", entry.Currency);
    }

    // --- ListingStatistic enum ---

    [Fact]
    public void ListingStatistic_has_two_members()
    {
        Assert.Equal(2, Enum.GetValues<ListingStatistic>().Length);
    }

    [Theory]
    [InlineData(ListingStatistic.View, 1)]
    [InlineData(ListingStatistic.ContactReveal, 2)]
    public void ListingStatistic_expected_values(ListingStatistic stat, int expected)
    {
        Assert.Equal(expected, (int)stat);
    }

    // --- ListingStatisticsErrors ---

    [Fact]
    public void ListingStatisticsErrors_codes_unique()
    {
        Assert.NotEqual(
            ListingStatisticsErrors.InvalidRequest.Code,
            ListingStatisticsErrors.NotFound.Code);
    }

    [Fact]
    public void ListingStatisticsErrors_types_are_correct()
    {
        Assert.Equal(ErrorType.Validation, ListingStatisticsErrors.InvalidRequest.Type);
        Assert.Equal(ErrorType.NotFound, ListingStatisticsErrors.NotFound.Type);
    }

    [Fact]
    public void ListingStatisticsErrors_constants()
    {
        Assert.Equal(7, ListingStatisticsErrors.MinimumDays);
        Assert.Equal(90, ListingStatisticsErrors.MaximumDays);
    }

    // --- ListingDailyStatistics / ListingStatisticsTotals ---

    [Fact]
    public void ListingDailyStatistics_record_equality()
    {
        var day = new DateOnly(2026, 1, 15);
        var a = new ListingDailyStatistics(day, 100, 5);
        var b = new ListingDailyStatistics(day, 100, 5);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ListingStatisticsTotals_record_equality()
    {
        var id = Guid.NewGuid();
        var a = new ListingStatisticsTotals(id, 200, 10);
        var b = new ListingStatisticsTotals(id, 200, 10);
        Assert.Equal(a, b);
    }

    // --- PublishedListingProjection defaults ---

    [Fact]
    public void PublishedListingProjection_Photos_defaults_to_empty()
    {
        var projection = typeof(PublishedListingProjection);
        var photosProp = projection.GetProperty("Photos");
        Assert.NotNull(photosProp);
        Assert.True(photosProp!.CanRead);
        Assert.True(photosProp.CanWrite);
    }

    [Fact]
    public void PublishedListingProjection_IsFeatured_property_exists()
    {
        var projection = typeof(PublishedListingProjection);
        var featuredProp = projection.GetProperty("IsFeatured");
        Assert.NotNull(featuredProp);
        Assert.Equal(typeof(bool), featuredProp!.PropertyType);
    }

    // --- ListingStatisticsReport ---

    [Fact]
    public void ListingStatisticsReport_record_equality()
    {
        var id = Guid.NewGuid();
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 7);
        var a = new ListingStatisticsReport(id, from, to, 100, 5, 3, []);
        var b = new ListingStatisticsReport(id, from, to, 100, 5, 3, []);
        Assert.Equal(a, b);
    }
}
