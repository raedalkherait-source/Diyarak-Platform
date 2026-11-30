using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedAgencyPackageTests
{
    private static readonly DateTimeOffset Now = new(2025, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MaximumNoteLength_is_500()
    {
        Assert.Equal(500, AgencyPackage.MaximumNoteLength);
    }

    [Fact]
    public void DefaultFreeQuota_is_5()
    {
        Assert.Equal(5, AgencyPackage.DefaultFreeQuota);
    }

    [Fact]
    public void Note_at_exact_max_length_is_accepted()
    {
        string note = new('N', AgencyPackage.MaximumNoteLength);
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddDays(30), note, Now);
        Assert.Equal(AgencyPackage.MaximumNoteLength, package.Note!.Length);
    }

    [Fact]
    public void Note_with_newlines_is_accepted()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddDays(30), "line1\nline2\r\nline3", Now);
        Assert.Equal("line1\nline2\r\nline3", package.Note);
    }

    [Fact]
    public void Note_is_trimmed()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddDays(30), "  padded  ", Now);
        Assert.Equal("padded", package.Note);
    }

    [Fact]
    public void IsActive_false_at_exact_expiry()
    {
        DateTimeOffset expiry = Now.AddDays(30);
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, expiry, null, Now);
        Assert.False(package.IsActive(expiry));
    }

    [Fact]
    public void IsActive_true_one_tick_before_expiry()
    {
        DateTimeOffset expiry = Now.AddDays(30);
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, expiry, null, Now);
        Assert.True(package.IsActive(expiry.AddTicks(-1)));
    }

    [Fact]
    public void Revoke_sets_RevokedAt()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10, Now.AddDays(30), null, Now);
        DateTimeOffset revokeTime = Now.AddDays(5);
        package.Revoke(revokeTime);
        Assert.Equal(revokeTime, package.RevokedAt);
    }

    [Fact]
    public void Restore_roundtrip()
    {
        Guid id = Guid.NewGuid();
        Guid agencyId = Guid.NewGuid();
        DateTimeOffset revokedAt = Now.AddDays(10);

        AgencyPackage restored = AgencyPackage.Restore(id, agencyId, 50, Now.AddDays(60), "admin note", Now, true, revokedAt);

        Assert.Equal(id, restored.Id);
        Assert.Equal(agencyId, restored.AgencyId);
        Assert.Equal(50, restored.ListingQuota);
        Assert.Equal("admin note", restored.Note);
        Assert.True(restored.IsRevoked);
        Assert.Equal(revokedAt, restored.RevokedAt);
    }

    [Fact]
    public void Quota_of_one_is_accepted()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 1, Now.AddDays(1), null, Now);
        Assert.Equal(1, package.ListingQuota);
    }

    [Fact]
    public void Large_quota_is_accepted()
    {
        AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), Guid.NewGuid(), 10_000, Now.AddDays(365), null, Now);
        Assert.Equal(10_000, package.ListingQuota);
    }
}
