using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class AgencyTests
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
    public void Create_sets_all_fields()
    {
        Agency a = Valid();

        Assert.Equal(OwnerId, a.OwnerUserId);
        Assert.Equal("مكتب الأمل العقاري", a.Name);
        Assert.Equal("Damascus", a.Governorate);
        Assert.Equal("دمشق", a.City);
        Assert.Equal(AgencyVerificationStatus.None, a.VerificationStatus);
        Assert.False(a.IsVerified);
    }

    [Fact]
    public void Rejects_empty_owner_id()
    {
        Assert.Throws<ArgumentException>(() =>
            Agency.Create(Guid.NewGuid(), Guid.Empty, "Test", null, null, "دمشق"));
    }

    [Fact]
    public void Rejects_name_shorter_than_minimum()
    {
        Assert.Throws<ArgumentException>(() => Valid(name: "أ"));
    }

    [Fact]
    public void Rejects_name_exceeding_maximum()
    {
        string longName = new('أ', Agency.MaximumNameLength + 1);
        Assert.Throws<ArgumentException>(() => Valid(name: longName));
    }

    [Fact]
    public void Rejects_empty_city()
    {
        Assert.Throws<ArgumentException>(() => Valid(city: ""));
    }

    [Fact]
    public void Accepts_null_governorate()
    {
        Agency a = Valid(governorate: null);
        Assert.Null(a.Governorate);
    }

    [Fact]
    public void Rejects_description_exceeding_maximum()
    {
        string longDesc = new('أ', Agency.MaximumDescriptionLength + 1);
        Assert.Throws<ArgumentException>(() => Valid(description: longDesc));
    }

    // Verification workflow

    [Fact]
    public void Request_verification_sets_pending()
    {
        Agency a = Valid();
        a.RequestVerification("REG-12345");

        Assert.Equal(AgencyVerificationStatus.Pending, a.VerificationStatus);
        Assert.Equal("REG-12345", a.RegistrationNumber);
    }

    [Fact]
    public void Verify_sets_verified_and_timestamp()
    {
        Agency a = Valid();
        a.RequestVerification("REG-12345");
        a.Verify(Now);

        Assert.True(a.IsVerified);
        Assert.Equal(Now, a.VerifiedAt);
    }

    [Fact]
    public void Reject_sets_rejected_with_note()
    {
        Agency a = Valid();
        a.RequestVerification("REG-12345");
        a.Reject("وثائق غير كافية");

        Assert.Equal(AgencyVerificationStatus.Rejected, a.VerificationStatus);
        Assert.Equal("وثائق غير كافية", a.VerificationNote);
    }

    [Fact]
    public void Cannot_verify_without_pending_request()
    {
        Agency a = Valid();
        Assert.Throws<InvalidOperationException>(() => a.Verify(Now));
    }

    [Fact]
    public void Cannot_reject_without_pending_request()
    {
        Agency a = Valid();
        Assert.Throws<InvalidOperationException>(() => a.Reject("note"));
    }

    [Fact]
    public void Cannot_request_verification_when_already_pending()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        Assert.Throws<InvalidOperationException>(() => a.RequestVerification("REG-2"));
    }

    [Fact]
    public void Cannot_request_verification_when_already_verified()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Verify(Now);
        Assert.Throws<InvalidOperationException>(() => a.RequestVerification("REG-2"));
    }

    [Fact]
    public void Can_re_request_after_rejection()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Reject("مرفوض");
        a.RequestVerification("REG-2");

        Assert.Equal(AgencyVerificationStatus.Pending, a.VerificationStatus);
        Assert.Equal("REG-2", a.RegistrationNumber);
        Assert.Null(a.VerificationNote);
    }

    // Rename resets verification (ADR-0068)

    [Fact]
    public void Rename_resets_verified_status()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Verify(Now);
        Assert.True(a.IsVerified);

        a.UpdateProfile("اسم جديد", null, "Damascus", "دمشق");

        Assert.Equal(AgencyVerificationStatus.None, a.VerificationStatus);
        Assert.Null(a.VerifiedAt);
    }

    [Fact]
    public void Rename_resets_pending_status()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");

        a.UpdateProfile("اسم آخر", null, "Damascus", "دمشق");

        Assert.Equal(AgencyVerificationStatus.None, a.VerificationStatus);
    }

    [Fact]
    public void Update_without_rename_keeps_verification()
    {
        Agency a = Valid();
        a.RequestVerification("REG-1");
        a.Verify(Now);

        a.UpdateProfile("مكتب الأمل العقاري", "وصف جديد", "Aleppo", "حلب");

        Assert.True(a.IsVerified);
        Assert.Equal(Now, a.VerifiedAt);
    }

    [Fact]
    public void A_name_waits_until_moderators_approve_it_verify_the_agency_or_take_it_down()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Agency Waiting()
        {
            Agency agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب الأمل", null, null, "حلب");
            Assert.True(agency.IsPublic);
            Assert.Throws<InvalidOperationException>(agency.Approve);
            agency.HoldForApproval(now);
            Assert.Equal((true, false), (agency.IsAwaitingApproval, agency.IsPublic));
            return agency;
        }

        Agency approved = Waiting();
        approved.Approve();
        Assert.True(approved.IsPublic);

        Agency verified = Waiting();
        verified.RequestVerification("123");
        verified.Verify(now);
        Assert.True(verified.IsPublic);

        // Taken down, it does not wait before its owner asks, and a new name changes nothing about that.
        Agency suspended = Waiting();
        suspended.Suspend("الاسم لغيرك");
        suspended.HoldForApproval(now);
        Assert.Equal((null, false, false), (suspended.ReviewRequestedAt, suspended.IsAwaitingApproval, suspended.IsPublic));
        suspended.Reinstate();
        Assert.True(suspended.IsPublic);
    }
}
