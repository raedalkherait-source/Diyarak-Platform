using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedOffPlanProjectTests
{
    private static readonly DateTimeOffset Now = new(2025, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static OffPlanProject CreateProject(
        string name = "Damascus Heights",
        string? description = null,
        string governorate = "Damascus",
        string district = "Mazzeh",
        ConstructionStatus status = ConstructionStatus.Planned,
        int totalUnits = 100,
        decimal? minPrice = null,
        decimal? maxPrice = null,
        DateOnly? expectedCompletion = null) =>
        OffPlanProject.Create(Guid.NewGuid(), Guid.NewGuid(), name, description, governorate, district, status, totalUnits, minPrice, maxPrice, expectedCompletion, Now);

    [Fact]
    public void MinimumNameLength_is_3()
    {
        Assert.Equal(3, OffPlanProject.MinimumNameLength);
    }

    [Fact]
    public void MaximumNameLength_is_120()
    {
        Assert.Equal(120, OffPlanProject.MaximumNameLength);
    }

    [Fact]
    public void MaximumDescriptionLength_is_4000()
    {
        Assert.Equal(4000, OffPlanProject.MaximumDescriptionLength);
    }

    [Fact]
    public void MaximumDistrictLength_is_100()
    {
        Assert.Equal(100, OffPlanProject.MaximumDistrictLength);
    }

    [Fact]
    public void Name_at_minimum_boundary()
    {
        OffPlanProject project = CreateProject(name: new string('A', OffPlanProject.MinimumNameLength));
        Assert.Equal(OffPlanProject.MinimumNameLength, project.Name.Length);
    }

    [Fact]
    public void Name_at_maximum_boundary()
    {
        OffPlanProject project = CreateProject(name: new string('A', OffPlanProject.MaximumNameLength));
        Assert.Equal(OffPlanProject.MaximumNameLength, project.Name.Length);
    }

    [Theory]
    [InlineData(ConstructionStatus.Planned)]
    [InlineData(ConstructionStatus.UnderConstruction)]
    [InlineData(ConstructionStatus.NearCompletion)]
    public void All_construction_statuses_accepted(ConstructionStatus status)
    {
        OffPlanProject project = CreateProject(status: status);
        Assert.Equal(status, project.ConstructionStatus);
    }

    [Fact]
    public void Rejects_negative_max_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateProject(maxPrice: -1m));
    }

    [Fact]
    public void Rejects_zero_max_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateProject(maxPrice: 0m));
    }

    [Fact]
    public void Rejects_zero_min_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateProject(minPrice: 0m));
    }

    [Fact]
    public void Description_at_max_length()
    {
        string desc = new('D', OffPlanProject.MaximumDescriptionLength);
        OffPlanProject project = CreateProject(description: desc);
        Assert.Equal(OffPlanProject.MaximumDescriptionLength, project.Description!.Length);
    }

    [Fact]
    public void Description_exceeding_max_rejected()
    {
        string desc = new('D', OffPlanProject.MaximumDescriptionLength + 1);
        Assert.Throws<ArgumentException>(() => CreateProject(description: desc));
    }

    [Fact]
    public void Blank_description_normalized_to_null()
    {
        OffPlanProject project = CreateProject(description: "   ");
        Assert.Null(project.Description);
    }

    [Fact]
    public void District_at_max_length()
    {
        string district = new('D', OffPlanProject.MaximumDistrictLength);
        OffPlanProject project = CreateProject(district: district);
        Assert.Equal(OffPlanProject.MaximumDistrictLength, project.District.Length);
    }

    [Fact]
    public void ExpectedCompletion_preserved()
    {
        DateOnly date = new(2027, 12, 31);
        OffPlanProject project = CreateProject(expectedCompletion: date);
        Assert.Equal(date, project.ExpectedCompletion);
    }

    [Fact]
    public void Null_expected_completion_accepted()
    {
        OffPlanProject project = CreateProject(expectedCompletion: null);
        Assert.Null(project.ExpectedCompletion);
    }

    [Fact]
    public void Restore_roundtrip()
    {
        Guid id = Guid.NewGuid();
        Guid agencyId = Guid.NewGuid();
        DateOnly completion = new(2028, 6, 15);

        OffPlanProject restored = OffPlanProject.Restore(
            id, agencyId, 3, "Tower A", "Luxury", "Aleppo", "Aziziyeh",
            ConstructionStatus.UnderConstruction, 50, 100_000m, 500_000m,
            completion, true, Now);

        Assert.Equal(id, restored.Id);
        Assert.Equal(agencyId, restored.AgencyId);
        Assert.Equal(3, restored.Version);
        Assert.Equal("Tower A", restored.Name);
        Assert.Equal("Luxury", restored.Description);
        Assert.Equal("Aleppo", restored.Governorate);
        Assert.Equal("Aziziyeh", restored.District);
        Assert.Equal(ConstructionStatus.UnderConstruction, restored.ConstructionStatus);
        Assert.Equal(50, restored.TotalUnits);
        Assert.Equal(100_000m, restored.MinPriceUsd);
        Assert.Equal(500_000m, restored.MaxPriceUsd);
        Assert.Equal(completion, restored.ExpectedCompletion);
        Assert.True(restored.IsPublished);
    }

    [Fact]
    public void Name_with_control_characters_rejected()
    {
        Assert.Throws<ArgumentException>(() => CreateProject(name: "Tower\0A"));
    }

    [Fact]
    public void Update_validates_all_fields()
    {
        OffPlanProject project = CreateProject(totalUnits: 50);
        project.Update("New Name", "New desc", "Homs", "Center", ConstructionStatus.NearCompletion, 200, 50_000m, 300_000m, new DateOnly(2029, 1, 1));
        Assert.Equal("New Name", project.Name);
        Assert.Equal(200, project.TotalUnits);
        Assert.Equal(ConstructionStatus.NearCompletion, project.ConstructionStatus);
    }

    [Fact]
    public void Initial_version_is_1()
    {
        OffPlanProject project = CreateProject();
        Assert.Equal(1, project.Version);
    }

    [Fact]
    public void Min_price_equal_to_max_accepted()
    {
        OffPlanProject project = CreateProject(minPrice: 100_000m, maxPrice: 100_000m);
        Assert.Equal(100_000m, project.MinPriceUsd);
        Assert.Equal(100_000m, project.MaxPriceUsd);
    }
}
