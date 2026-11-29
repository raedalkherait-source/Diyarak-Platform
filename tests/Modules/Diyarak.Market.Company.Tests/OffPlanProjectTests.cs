using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class OffPlanProjectTests
{
    private static readonly Guid AgencyId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2025, 6, 1, 10, 0, 0, TimeSpan.Zero);

    private static OffPlanProject Valid(
        string name = "مشروع الياسمين",
        string? description = null,
        string governorate = "Damascus",
        string district = "المزة",
        ConstructionStatus status = ConstructionStatus.UnderConstruction,
        int totalUnits = 50,
        decimal? minPrice = 80_000m,
        decimal? maxPrice = 200_000m,
        DateOnly? completion = null) =>
        OffPlanProject.Create(Guid.NewGuid(), AgencyId, name, description, governorate, district, status, totalUnits, minPrice, maxPrice, completion, Now);

    [Fact]
    public void Create_sets_all_fields()
    {
        var completion = new DateOnly(2026, 12, 31);
        OffPlanProject p = OffPlanProject.Create(Guid.NewGuid(), AgencyId, "مشروع", null, "Aleppo", "الحمدانية", ConstructionStatus.Planned, 20, 50_000m, 100_000m, completion, Now);

        Assert.Equal(AgencyId, p.AgencyId);
        Assert.Equal("مشروع", p.Name);
        Assert.Equal("Aleppo", p.Governorate);
        Assert.Equal("الحمدانية", p.District);
        Assert.Equal(ConstructionStatus.Planned, p.ConstructionStatus);
        Assert.Equal(20, p.TotalUnits);
        Assert.Equal(50_000m, p.MinPriceUsd);
        Assert.Equal(100_000m, p.MaxPriceUsd);
        Assert.Equal(completion, p.ExpectedCompletion);
        Assert.False(p.IsPublished);
    }

    [Fact]
    public void Rejects_empty_agency_id()
    {
        Assert.Throws<ArgumentException>(() =>
            OffPlanProject.Create(Guid.NewGuid(), Guid.Empty, "Test", null, "Damascus", "d", ConstructionStatus.Planned, 1, null, null, null, Now));
    }

    [Fact]
    public void Rejects_name_shorter_than_minimum()
    {
        Assert.Throws<ArgumentException>(() => Valid(name: "ab"));
    }

    [Fact]
    public void Rejects_name_exceeding_maximum()
    {
        string longName = new('أ', OffPlanProject.MaximumNameLength + 1);
        Assert.Throws<ArgumentException>(() => Valid(name: longName));
    }

    [Fact]
    public void Rejects_empty_governorate()
    {
        Assert.Throws<ArgumentException>(() => Valid(governorate: ""));
    }

    [Fact]
    public void Rejects_empty_district()
    {
        Assert.Throws<ArgumentException>(() => Valid(district: ""));
    }

    [Fact]
    public void Rejects_invalid_construction_status()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid(status: (ConstructionStatus)999));
    }

    [Fact]
    public void Rejects_zero_total_units()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid(totalUnits: 0));
    }

    [Fact]
    public void Rejects_negative_min_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid(minPrice: -1m));
    }

    [Fact]
    public void Rejects_min_price_greater_than_max()
    {
        Assert.Throws<ArgumentException>(() => Valid(minPrice: 200_000m, maxPrice: 100_000m));
    }

    [Fact]
    public void Accepts_null_prices()
    {
        OffPlanProject p = Valid(minPrice: null, maxPrice: null);
        Assert.Null(p.MinPriceUsd);
        Assert.Null(p.MaxPriceUsd);
    }

    [Fact]
    public void Publish_then_unpublish()
    {
        OffPlanProject p = Valid();
        Assert.False(p.IsPublished);

        p.Publish();
        Assert.True(p.IsPublished);

        p.Unpublish();
        Assert.False(p.IsPublished);
    }

    [Fact]
    public void Publish_twice_throws()
    {
        OffPlanProject p = Valid();
        p.Publish();
        Assert.Throws<InvalidOperationException>(() => p.Publish());
    }

    [Fact]
    public void Unpublish_when_not_published_throws()
    {
        OffPlanProject p = Valid();
        Assert.Throws<InvalidOperationException>(() => p.Unpublish());
    }

    [Fact]
    public void Description_with_control_characters_rejected()
    {
        Assert.Throws<ArgumentException>(() => Valid(description: "text\x03here"));
    }

    [Fact]
    public void Description_allows_newlines()
    {
        OffPlanProject p = Valid(description: "سطر\nسطر");
        Assert.Contains("\n", p.Description);
    }

    [Fact]
    public void Update_changes_fields()
    {
        OffPlanProject p = Valid();
        p.Update("اسم جديد", "وصف", "Homs", "الوعر", ConstructionStatus.NearCompletion, 100, 90_000m, 300_000m, new DateOnly(2027, 6, 1));

        Assert.Equal("اسم جديد", p.Name);
        Assert.Equal("Homs", p.Governorate);
        Assert.Equal(ConstructionStatus.NearCompletion, p.ConstructionStatus);
        Assert.Equal(100, p.TotalUnits);
    }
}
