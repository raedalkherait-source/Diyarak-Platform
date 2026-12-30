using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedEmailVerificationOutcomeTests
{
    [Fact]
    public void Has_five_members()
    {
        var values = Enum.GetValues<EmailVerificationOutcome>();
        Assert.Equal(5, values.Length);
    }

    [Theory]
    [InlineData(EmailVerificationOutcome.Verified, 1)]
    [InlineData(EmailVerificationOutcome.InvalidCode, 2)]
    [InlineData(EmailVerificationOutcome.Expired, 3)]
    [InlineData(EmailVerificationOutcome.TooManyAttempts, 4)]
    [InlineData(EmailVerificationOutcome.AlreadyUsed, 5)]
    public void Members_have_expected_values(EmailVerificationOutcome outcome, int expected)
    {
        Assert.Equal(expected, (int)outcome);
    }

    [Fact]
    public void Values_are_contiguous_starting_at_one()
    {
        var values = Enum.GetValues<EmailVerificationOutcome>().Select(v => (int)v).OrderBy(v => v).ToArray();
        Assert.Equal(1, values[0]);
        for (int i = 1; i < values.Length; i++)
            Assert.Equal(values[i - 1] + 1, values[i]);
    }

    [Fact]
    public void Undefined_value_is_not_defined()
    {
        Assert.False(Enum.IsDefined((EmailVerificationOutcome)0));
        Assert.False(Enum.IsDefined((EmailVerificationOutcome)99));
    }

    [Fact]
    public void Only_Verified_indicates_success()
    {
        Assert.Equal(EmailVerificationOutcome.Verified, (EmailVerificationOutcome)1);
        foreach (var v in Enum.GetValues<EmailVerificationOutcome>().Where(v => v != EmailVerificationOutcome.Verified))
            Assert.NotEqual(1, (int)v);
    }
}
