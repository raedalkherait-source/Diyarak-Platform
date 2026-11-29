using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class AgencyPackageTests
{
    private static readonly Guid AgencyId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2025, 6, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Expiry = Now.AddMonths(6);

    private static AgencyPackage Valid(int quota = 50, string? note = null) =>
        AgencyPackage.Create(Guid.NewGuid(), AgencyId, quota, Expiry, note, Now);

    [Fact]
    public void Create_sets_all_fields()
    {
        AgencyPackage p = Valid(note: "باقة تجريبية");

        Assert.Equal(AgencyId, p.AgencyId);
        Assert.Equal(50, p.ListingQuota);
        Assert.Equal(Expiry, p.ExpiresAt);
        Assert.Equal("باقة تجريبية", p.Note);
        Assert.Equal(Now, p.CreatedAt);
        Assert.False(p.IsRevoked);
        Assert.Null(p.RevokedAt);
    }

    [Fact]
    public void Is_active_before_expiry()
    {
        AgencyPackage p = Valid();
        Assert.True(p.IsActive(Now.AddMonths(3)));
    }

    [Fact]
    public void Is_not_active_after_expiry()
    {
        AgencyPackage p = Valid();
        Assert.False(p.IsActive(Expiry.AddSeconds(1)));
    }

    [Fact]
    public void Revoke_marks_inactive()
    {
        AgencyPackage p = Valid();
        DateTimeOffset revokeTime = Now.AddDays(10);
        p.Revoke(revokeTime);

        Assert.True(p.IsRevoked);
        Assert.Equal(revokeTime, p.RevokedAt);
        Assert.False(p.IsActive(Now));
    }

    [Fact]
    public void Double_revoke_throws()
    {
        AgencyPackage p = Valid();
        p.Revoke(Now);
        Assert.Throws<InvalidOperationException>(() => p.Revoke(Now));
    }

    [Fact]
    public void Rejects_empty_agency_id()
    {
        Assert.Throws<ArgumentException>(() =>
            AgencyPackage.Create(Guid.NewGuid(), Guid.Empty, 10, Expiry, null, Now));
    }

    [Fact]
    public void Rejects_zero_quota()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid(quota: 0));
    }

    [Fact]
    public void Rejects_negative_quota()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Valid(quota: -1));
    }

    [Fact]
    public void Rejects_expiry_before_creation()
    {
        Assert.Throws<ArgumentException>(() =>
            AgencyPackage.Create(Guid.NewGuid(), AgencyId, 10, Now.AddSeconds(-1), null, Now));
    }

    [Fact]
    public void Rejects_expiry_equal_to_creation()
    {
        Assert.Throws<ArgumentException>(() =>
            AgencyPackage.Create(Guid.NewGuid(), AgencyId, 10, Now, null, Now));
    }

    [Fact]
    public void Null_note_stored_as_null()
    {
        AgencyPackage p = Valid(note: null);
        Assert.Null(p.Note);
    }

    [Fact]
    public void Blank_note_normalized_to_null()
    {
        AgencyPackage p = Valid(note: "   ");
        Assert.Null(p.Note);
    }

    [Fact]
    public void Rejects_note_exceeding_max_length()
    {
        string longNote = new('أ', AgencyPackage.MaximumNoteLength + 1);
        Assert.Throws<ArgumentException>(() => Valid(note: longNote));
    }

    [Fact]
    public void Rejects_note_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => Valid(note: "note\x01here"));
    }
}
