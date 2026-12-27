using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ContractorTests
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
    public void Create_sets_all_fields()
    {
        Contractor c = ValidContractor();

        Assert.Equal(OwnerId, c.OwnerUserId);
        Assert.Equal("أحمد للبناء", c.Name);
        Assert.Equal("Damascus", c.Governorate);
        Assert.Equal("المزة", c.District);
        Assert.Equal(ContractorSpecialty.GeneralConstruction, c.Specialty);
        Assert.Equal("+963911222333", c.Phone);
        Assert.False(c.IsPublished);
        Assert.Equal(Now, c.CreatedAt);
    }

    [Fact]
    public void Rejects_empty_owner_id()
    {
        Assert.Throws<ArgumentException>(() =>
            Contractor.Create(Guid.NewGuid(), Guid.Empty, "Test", null, "Damascus", null, ContractorSpecialty.Plumbing, "+963", Now));
    }

    [Fact]
    public void Rejects_name_shorter_than_minimum()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(name: "أ"));
    }

    [Fact]
    public void Rejects_name_exceeding_maximum()
    {
        string longName = new('أ', Contractor.MaximumNameLength + 1);
        Assert.Throws<ArgumentException>(() => ValidContractor(name: longName));
    }

    [Fact]
    public void Rejects_name_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(name: "Name\x00Here"));
    }

    [Fact]
    public void Rejects_empty_phone()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(phone: ""));
    }

    [Fact]
    public void Rejects_phone_exceeding_max_length()
    {
        string longPhone = new('1', Contractor.MaximumPhoneLength + 1);
        Assert.Throws<ArgumentException>(() => ValidContractor(phone: longPhone));
    }

    [Fact]
    public void Rejects_empty_governorate()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(governorate: ""));
    }

    [Fact]
    public void Rejects_description_exceeding_max_length()
    {
        string longDesc = new('أ', Contractor.MaximumDescriptionLength + 1);
        Assert.Throws<ArgumentException>(() => ValidContractor(description: longDesc));
    }

    [Fact]
    public void Rejects_description_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(description: "text\x02here"));
    }

    [Fact]
    public void Allows_newlines_in_description()
    {
        Contractor c = ValidContractor(description: "سطر أول\nسطر ثاني");
        Assert.Contains("\n", c.Description);
    }

    [Fact]
    public void Blank_district_is_normalized_to_null()
    {
        Contractor c = ValidContractor(district: "   ");
        Assert.Null(c.District);
    }

    [Fact]
    public void Blank_description_is_normalized_to_null()
    {
        Contractor c = ValidContractor(description: "   ");
        Assert.Null(c.Description);
    }

    [Fact]
    public void Rejects_invalid_specialty_enum()
    {
        Assert.Throws<ArgumentException>(() => ValidContractor(specialty: (ContractorSpecialty)999));
    }

    [Fact]
    public void Publish_and_unpublish_toggle_state()
    {
        Contractor c = ValidContractor();
        Assert.False(c.IsPublished);

        c.Publish();
        Assert.True(c.IsPublished);

        c.Unpublish();
        Assert.False(c.IsPublished);
    }

    [Fact]
    public void Update_changes_fields()
    {
        Contractor c = ValidContractor();
        c.Update("اسم جديد", "وصف", "Aleppo", "الحلبوني", ContractorSpecialty.Electrical, "+963922111222");

        Assert.Equal("اسم جديد", c.Name);
        Assert.Equal("وصف", c.Description);
        Assert.Equal("Aleppo", c.Governorate);
        Assert.Equal("الحلبوني", c.District);
        Assert.Equal(ContractorSpecialty.Electrical, c.Specialty);
        Assert.Equal("+963922111222", c.Phone);
    }

    [Fact]
    public void Only_a_draft_never_published_waits_for_moderators()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Contractor profile = Contractor.Create(
            Guid.NewGuid(), Guid.NewGuid(), "ورشة", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944000111", now);

        Assert.Throws<InvalidOperationException>(profile.Approve);
        Assert.Throws<InvalidOperationException>(() => profile.Reject("سبب"));
        Assert.Throws<InvalidOperationException>(profile.WithdrawFromReview);

        profile.SubmitForReview(now);
        Assert.True(profile.IsAwaitingApproval);
        Assert.Throws<InvalidOperationException>(profile.Publish);
        Assert.Throws<InvalidOperationException>(() => profile.SubmitForReview(now));
        Assert.Throws<ArgumentException>(() => profile.Reject(" "));

        profile.Reject(" الاسم غير صحيح ");
        Assert.Equal(("الاسم غير صحيح", false), (profile.RejectionReason, profile.IsAwaitingApproval));

        profile.SubmitForReview(now);
        Assert.Null(profile.RejectionReason);
        profile.Approve();
        Assert.Equal((true, true, false), (profile.IsPublished, profile.WasPublished, profile.IsAwaitingApproval));

        profile.Unpublish();
        Assert.Throws<InvalidOperationException>(() => profile.SubmitForReview(now));

        // A suspended profile that waits for another look does not wait for its first publication.
        profile.Publish();
        profile.Suspend("سبب");
        profile.RequestReview(now);
        Assert.False(profile.IsAwaitingApproval);
        Assert.Throws<InvalidOperationException>(profile.Approve);
    }
}
