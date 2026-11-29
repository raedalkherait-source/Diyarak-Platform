using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class PhoneVerificationCodeTests
{
    [Fact]
    public void Generate_returns_six_digit_string()
    {
        string code = PhoneVerificationCode.Generate();

        Assert.Equal(6, code.Length);
        Assert.True(code.All(char.IsAsciiDigit));
    }

    [Fact]
    public void Generate_pads_with_leading_zeros()
    {
        // Run many times to verify format is always 6 chars (even when value < 100000)
        for (int i = 0; i < 100; i++)
        {
            string code = PhoneVerificationCode.Generate();
            Assert.Equal(6, code.Length);
        }
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData("000000", true)]
    [InlineData("999999", true)]
    public void IsWellFormed_accepts_valid_codes(string code, bool expected)
    {
        Assert.Equal(expected, PhoneVerificationCode.IsWellFormed(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    [InlineData("abcdef")]
    [InlineData("12 345")]
    public void IsWellFormed_rejects_invalid_codes(string? code)
    {
        Assert.False(PhoneVerificationCode.IsWellFormed(code));
    }

    [Fact]
    public void Hash_is_deterministic()
    {
        Guid challengeId = Guid.NewGuid();
        string code = "123456";

        string hash1 = PhoneVerificationCode.Hash(challengeId, code);
        string hash2 = PhoneVerificationCode.Hash(challengeId, code);

        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Hash_differs_for_different_challenges()
    {
        string code = "123456";
        string hash1 = PhoneVerificationCode.Hash(Guid.NewGuid(), code);
        string hash2 = PhoneVerificationCode.Hash(Guid.NewGuid(), code);

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Hash_differs_for_different_codes()
    {
        Guid challengeId = Guid.NewGuid();
        string hash1 = PhoneVerificationCode.Hash(challengeId, "123456");
        string hash2 = PhoneVerificationCode.Hash(challengeId, "654321");

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Matches_returns_true_for_correct_code()
    {
        Guid challengeId = Guid.NewGuid();
        string code = "123456";
        string hash = PhoneVerificationCode.Hash(challengeId, code);

        Assert.True(PhoneVerificationCode.Matches(challengeId, code, hash));
    }

    [Fact]
    public void Matches_returns_false_for_wrong_code()
    {
        Guid challengeId = Guid.NewGuid();
        string hash = PhoneVerificationCode.Hash(challengeId, "123456");

        Assert.False(PhoneVerificationCode.Matches(challengeId, "654321", hash));
    }

    [Fact]
    public void Matches_returns_false_for_wrong_challenge()
    {
        Guid challengeId = Guid.NewGuid();
        string code = "123456";
        string hash = PhoneVerificationCode.Hash(challengeId, code);

        Assert.False(PhoneVerificationCode.Matches(Guid.NewGuid(), code, hash));
    }
}
