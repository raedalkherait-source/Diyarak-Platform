using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedAgencyVerificationStatusTests
{
    [Fact]
    public void Has_four_members()
    {
        Assert.Equal(4, Enum.GetValues<AgencyVerificationStatus>().Length);
    }

    [Theory]
    [InlineData(AgencyVerificationStatus.None, 0)]
    [InlineData(AgencyVerificationStatus.Pending, 1)]
    [InlineData(AgencyVerificationStatus.Verified, 2)]
    [InlineData(AgencyVerificationStatus.Rejected, 3)]
    public void Members_have_expected_values(AgencyVerificationStatus status, int expected)
    {
        Assert.Equal(expected, (int)status);
    }

    [Fact]
    public void Default_is_none()
    {
        Assert.Equal(AgencyVerificationStatus.None, default);
    }

    [Fact]
    public void Undefined_value_is_not_defined()
    {
        Assert.False(Enum.IsDefined((AgencyVerificationStatus)99));
    }
}
