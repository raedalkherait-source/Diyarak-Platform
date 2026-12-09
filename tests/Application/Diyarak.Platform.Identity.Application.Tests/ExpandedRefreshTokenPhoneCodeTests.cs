using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class ExpandedRefreshTokenPhoneCodeTests
{
    [Fact]
    public void Create_token_contains_session_id()
    {
        Guid sessionId = Guid.NewGuid();
        (string token, _) = RefreshTokens.Create(sessionId);
        Assert.StartsWith(sessionId.ToString("N"), token);
    }

    [Fact]
    public void Create_token_has_separator_at_position_32()
    {
        (string token, _) = RefreshTokens.Create(Guid.NewGuid());
        Assert.Equal('.', token[32]);
    }

    [Fact]
    public void Create_secret_part_is_at_least_32_chars()
    {
        (string token, _) = RefreshTokens.Create(Guid.NewGuid());
        string secret = token[(token.IndexOf('.') + 1)..];
        Assert.True(secret.Length >= 32);
    }

    [Fact]
    public void Create_hash_is_hex_string()
    {
        (_, string hash) = RefreshTokens.Create(Guid.NewGuid());
        Assert.Equal(64, hash.Length);
        Assert.All(hash, c => Assert.True(char.IsAsciiHexDigit(c)));
    }

    [Fact]
    public void Create_different_sessions_produce_different_tokens()
    {
        (string a, _) = RefreshTokens.Create(Guid.NewGuid());
        (string b, _) = RefreshTokens.Create(Guid.NewGuid());
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void TryParse_extracts_session_id_and_secret()
    {
        Guid id = Guid.NewGuid();
        (string token, _) = RefreshTokens.Create(id);
        Assert.True(RefreshTokens.TryParse(token, out Guid parsed, out string secret));
        Assert.Equal(id, parsed);
        Assert.True(secret.Length >= 32);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short")]
    [InlineData("no-dot-at-position-32-xxxxxxxxxx")]
    public void TryParse_rejects_malformed(string? token)
    {
        Assert.False(RefreshTokens.TryParse(token, out _, out _));
    }

    [Fact]
    public void TryParse_rejects_non_guid_prefix()
    {
        string fake = "ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ.abcdefghijabcdefghijabcdefghijab";
        Assert.False(RefreshTokens.TryParse(fake, out _, out _));
    }

    [Fact]
    public void TryParse_rejects_short_secret()
    {
        Guid id = Guid.NewGuid();
        string token = $"{id:N}.abc";
        Assert.False(RefreshTokens.TryParse(token, out _, out _));
    }

    [Fact]
    public void Hash_same_input_produces_same_output()
    {
        string a = RefreshTokens.Hash("test-secret");
        string b = RefreshTokens.Hash("test-secret");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Hash_different_input_produces_different_output()
    {
        string a = RefreshTokens.Hash("secret-a");
        string b = RefreshTokens.Hash("secret-b");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void HashEquals_constant_time_matching()
    {
        string hash = RefreshTokens.Hash("my-secret");
        Assert.True(RefreshTokens.HashEquals(hash, hash));
    }

    [Fact]
    public void HashEquals_rejects_null()
    {
        Assert.False(RefreshTokens.HashEquals(null, "abc"));
    }

    [Fact]
    public void HashEquals_rejects_mismatch()
    {
        Assert.False(RefreshTokens.HashEquals("aaa", "bbb"));
    }

    [Fact]
    public void Roundtrip_create_parse_verify()
    {
        Guid id = Guid.NewGuid();
        (string token, string storedHash) = RefreshTokens.Create(id);
        Assert.True(RefreshTokens.TryParse(token, out Guid parsed, out string secret));
        Assert.Equal(id, parsed);
        string candidateHash = RefreshTokens.Hash(secret);
        Assert.True(RefreshTokens.HashEquals(storedHash, candidateHash));
    }

    // PhoneVerificationCode tests

    [Fact]
    public void Code_length_constant_is_6()
    {
        Assert.Equal(6, PhoneVerificationCode.Length);
    }

    [Fact]
    public void Generate_returns_6_digit_string()
    {
        string code = PhoneVerificationCode.Generate();
        Assert.Equal(6, code.Length);
        Assert.All(code, c => Assert.True(char.IsAsciiDigit(c)));
    }

    [Fact]
    public void Generate_returns_different_codes()
    {
        HashSet<string> codes = [];
        for (int i = 0; i < 20; i++) codes.Add(PhoneVerificationCode.Generate());
        Assert.True(codes.Count > 1);
    }

    [Fact]
    public void IsWellFormed_valid()
    {
        Assert.True(PhoneVerificationCode.IsWellFormed("123456"));
        Assert.True(PhoneVerificationCode.IsWellFormed("000000"));
        Assert.True(PhoneVerificationCode.IsWellFormed("999999"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("abcdef")]
    [InlineData("12 456")]
    public void IsWellFormed_rejects_invalid(string? code)
    {
        Assert.False(PhoneVerificationCode.IsWellFormed(code));
    }

    [Fact]
    public void Hash_is_deterministic()
    {
        Guid id = Guid.NewGuid();
        string a = PhoneVerificationCode.Hash(id, "123456");
        string b = PhoneVerificationCode.Hash(id, "123456");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Hash_differs_for_different_codes()
    {
        Guid id = Guid.NewGuid();
        Assert.NotEqual(
            PhoneVerificationCode.Hash(id, "111111"),
            PhoneVerificationCode.Hash(id, "222222"));
    }

    [Fact]
    public void Hash_differs_for_different_challenges()
    {
        Assert.NotEqual(
            PhoneVerificationCode.Hash(Guid.NewGuid(), "123456"),
            PhoneVerificationCode.Hash(Guid.NewGuid(), "123456"));
    }

    [Fact]
    public void Matches_correct_code()
    {
        Guid id = Guid.NewGuid();
        string hash = PhoneVerificationCode.Hash(id, "654321");
        Assert.True(PhoneVerificationCode.Matches(id, "654321", hash));
    }

    [Fact]
    public void Matches_rejects_wrong_code()
    {
        Guid id = Guid.NewGuid();
        string hash = PhoneVerificationCode.Hash(id, "654321");
        Assert.False(PhoneVerificationCode.Matches(id, "000000", hash));
    }

    [Fact]
    public void Matches_rejects_wrong_challenge()
    {
        Guid id = Guid.NewGuid();
        string hash = PhoneVerificationCode.Hash(id, "654321");
        Assert.False(PhoneVerificationCode.Matches(Guid.NewGuid(), "654321", hash));
    }
}
