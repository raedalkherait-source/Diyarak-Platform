using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedAgencyTests
{
    private static readonly Guid OwnerId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2025, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static Agency Valid(
        string name = "مكتب الأمل العقاري",
        string? description = null,
        string? governorate = "Damascus",
        string city = "دمشق") =>
        Agency.Create(Guid.NewGuid(), OwnerId, name, description, governorate, city);

    [Fact]
    public void MinimumNameLength_is_2() => Assert.Equal(2, Agency.MinimumNameLength);

    [Fact]
    public void MaximumNameLength_is_80() => Assert.Equal(80, Agency.MaximumNameLength);

    [Fact]
    public void MaximumDescriptionLength_is_1000() => Assert.Equal(1000, Agency.MaximumDescriptionLength);

    [Fact]
    public void MaximumCityLength_is_100() => Assert.Equal(100, Agency.MaximumCityLength);

    [Fact]
    public void Rejects_name_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => Valid(name: "مكتب\x00عقاري"));
    }

    [Fact]
    public void Rejects_city_exceeding_maximum()
    {
        string longCity = new('د', Agency.MaximumCityLength + 1);
        Assert.Throws<ArgumentException>(() => Valid(city: longCity));
    }

    [Fact]
    public void Blank_description_is_normalized_to_null()
    {
        Agency a = Valid(description: "   ");
        Assert.Null(a.Description);
    }

    [Fact]
    public void Allows_newlines_in_description()
    {
        Agency a = Valid(description: "سطر أول\nسطر ثاني");
        Assert.Contains("\n", a.Description);
    }

    [Fact]
    public void Rejects_description_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => Valid(description: "وصف\x02جيد"));
    }

    [Fact]
    public void Rejects_empty_registration_number()
    {
        Agency a = Valid();
        Assert.Throws<ArgumentException>(() => a.RequestVerification(""));
    }

    [Fact]
    public void Rejects_registration_number_exceeding_maximum()
    {
        Agency a = Valid();
        string longReg = new('R', Agency.MaximumRegistrationLength + 1);
        Assert.Throws<ArgumentException>(() => a.RequestVerification(longReg));
    }

    [Fact]
    public void Rejects_rejection_note_exceeding_maximum()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        string longNote = new('ن', Agency.MaximumNoteLength + 1);
        Assert.Throws<ArgumentException>(() => a.Reject(longNote));
    }

    [Fact]
    public void Accepts_name_at_minimum_length()
    {
        Agency a = Valid(name: "مك");
        Assert.Equal("مك", a.Name);
    }

    [Fact]
    public void Accepts_name_at_maximum_length()
    {
        string maxName = new('أ', Agency.MaximumNameLength);
        Agency a = Valid(name: maxName);
        Assert.Equal(Agency.MaximumNameLength, a.Name.Length);
    }

    [Fact]
    public void Re_request_after_rejection_clears_note()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Reject("ملاحظة");
        Assert.Equal("ملاحظة", a.VerificationNote);

        a.RequestVerification("REG-2");
        Assert.Null(a.VerificationNote);
    }

    [Fact]
    public void Rename_during_rejected_keeps_none_status()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Reject("مرفوض");

        a.UpdateProfile("اسم مختلف", null, "Damascus", "دمشق");
        Assert.Equal(AgencyVerificationStatus.Rejected, a.VerificationStatus);
    }
}
