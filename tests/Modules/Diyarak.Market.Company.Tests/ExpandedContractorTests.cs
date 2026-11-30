using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedContractorTests
{
    private static readonly Guid OwnerId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2025, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static Contractor ValidContractor(
        string name = "أحمد للبناء",
        string? description = null,
        string governorate = "Damascus",
        string? district = "المزة",
        ContractorSpecialty specialty = ContractorSpecialty.GeneralConstruction,
        string phone = "+963911222333") =>
        Contractor.Create(Guid.NewGuid(), OwnerId, name, description, governorate, district, specialty, phone, Now);

    [Fact]
    public void MinimumNameLength_is_2() => Assert.Equal(2, Contractor.MinimumNameLength);

    [Fact]
    public void MaximumNameLength_is_100() => Assert.Equal(100, Contractor.MaximumNameLength);

    [Fact]
    public void MaximumDescriptionLength_is_2000() => Assert.Equal(2000, Contractor.MaximumDescriptionLength);

    [Fact]
    public void MaximumPhoneLength_is_20() => Assert.Equal(20, Contractor.MaximumPhoneLength);

    [Fact]
    public void Accepts_name_at_minimum_length()
    {
        Contractor c = ValidContractor(name: "مق");
        Assert.Equal("مق", c.Name);
    }

    [Fact]
    public void Accepts_name_at_maximum_length()
    {
        string maxName = new('أ', Contractor.MaximumNameLength);
        Contractor c = ValidContractor(name: maxName);
        Assert.Equal(Contractor.MaximumNameLength, c.Name.Length);
    }

    [Fact]
    public void Publish_is_idempotent()
    {
        Contractor c = ValidContractor();
        c.Publish();
        c.Publish();
        Assert.True(c.IsPublished);
    }

    [Fact]
    public void Unpublish_is_idempotent()
    {
        Contractor c = ValidContractor();
        c.Unpublish();
        Assert.False(c.IsPublished);
    }

    [Fact]
    public void Null_district_accepted()
    {
        Contractor c = ValidContractor(district: null);
        Assert.Null(c.District);
    }

    [Theory]
    [InlineData(ContractorSpecialty.GeneralConstruction)]
    [InlineData(ContractorSpecialty.InteriorDesign)]
    [InlineData(ContractorSpecialty.Plumbing)]
    [InlineData(ContractorSpecialty.Electrical)]
    [InlineData(ContractorSpecialty.Painting)]
    [InlineData(ContractorSpecialty.Tiling)]
    [InlineData(ContractorSpecialty.Carpentry)]
    [InlineData(ContractorSpecialty.Landscaping)]
    [InlineData(ContractorSpecialty.Demolition)]
    [InlineData(ContractorSpecialty.Surveying)]
    public void All_specialties_are_accepted(ContractorSpecialty specialty)
    {
        Contractor c = ValidContractor(specialty: specialty);
        Assert.Equal(specialty, c.Specialty);
    }

    [Fact]
    public void Update_validates_control_chars_in_name()
    {
        Contractor c = ValidContractor();
        Assert.Throws<ArgumentException>(() =>
            c.Update("اسم\x01جديد", null, "Damascus", null, ContractorSpecialty.Plumbing, "+963"));
    }
}
