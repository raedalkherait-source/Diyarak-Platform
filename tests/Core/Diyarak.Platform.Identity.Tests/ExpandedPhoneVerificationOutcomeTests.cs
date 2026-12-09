using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedPhoneVerificationOutcomeTests
{
    [Fact]
    public void Has_five_members()
    {
        var values = Enum.GetValues<PhoneVerificationOutcome>();
        Assert.Equal(5, values.Length);
    }

    [Theory]
    [InlineData(PhoneVerificationOutcome.Verified, 1)]
    [InlineData(PhoneVerificationOutcome.InvalidCode, 2)]
    [InlineData(PhoneVerificationOutcome.Expired, 3)]
    [InlineData(PhoneVerificationOutcome.TooManyAttempts, 4)]
    [InlineData(PhoneVerificationOutcome.AlreadyUsed, 5)]
    public void Members_have_expected_values(PhoneVerificationOutcome outcome, int expected)
    {
        Assert.Equal(expected, (int)outcome);
    }

    [Fact]
    public void Values_are_contiguous_starting_at_one()
    {
        var values = Enum.GetValues<PhoneVerificationOutcome>().Select(v => (int)v).OrderBy(v => v).ToArray();
        Assert.Equal(1, values[0]);
        for (int i = 1; i < values.Length; i++)
            Assert.Equal(values[i - 1] + 1, values[i]);
    }

    [Fact]
    public void Undefined_value_is_not_defined()
    {
        Assert.False(Enum.IsDefined((PhoneVerificationOutcome)0));
        Assert.False(Enum.IsDefined((PhoneVerificationOutcome)99));
    }

    [Fact]
    public void Only_Verified_indicates_success()
    {
        Assert.Equal(PhoneVerificationOutcome.Verified, (PhoneVerificationOutcome)1);
        foreach (var v in Enum.GetValues<PhoneVerificationOutcome>().Where(v => v != PhoneVerificationOutcome.Verified))
            Assert.NotEqual(1, (int)v);
    }
}
