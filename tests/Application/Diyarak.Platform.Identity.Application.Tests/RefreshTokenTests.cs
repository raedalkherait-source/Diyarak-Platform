using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class RefreshTokenTests
{
    [Fact]
    public void Create_returns_token_and_hash()
    {
        Guid sessionId = Guid.NewGuid();
        (string token, string hash) = RefreshTokens.Create(sessionId);

        Assert.NotNull(token);
        Assert.NotNull(hash);
        Assert.Contains(".", token);
        Assert.StartsWith(sessionId.ToString("N"), token);
    }

    [Fact]
    public void Create_generates_unique_tokens()
    {
        Guid sessionId = Guid.NewGuid();
        (string token1, _) = RefreshTokens.Create(sessionId);
        (string token2, _) = RefreshTokens.Create(sessionId);

        Assert.NotEqual(token1, token2);
    }

    [Fact]
    public void TryParse_succeeds_for_valid_token()
    {
        Guid sessionId = Guid.NewGuid();
        (string token, _) = RefreshTokens.Create(sessionId);

        bool result = RefreshTokens.TryParse(token, out Guid parsedSessionId, out string secret);

        Assert.True(result);
        Assert.Equal(sessionId, parsedSessionId);
        Assert.True(secret.Length >= 32);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("too-short.abc")]
    public void TryParse_rejects_invalid_tokens(string? token)
    {
        Assert.False(RefreshTokens.TryParse(token, out _, out _));
    }

    [Fact]
    public void TryParse_rejects_token_over_200_chars()
    {
        string longToken = new('a', 201);
        Assert.False(RefreshTokens.TryParse(longToken, out _, out _));
    }

    [Fact]
    public void Hash_is_deterministic()
    {
        string secret = "test-secret-value-for-hashing-1234";
        Assert.Equal(RefreshTokens.Hash(secret), RefreshTokens.Hash(secret));
    }

    [Fact]
    public void HashEquals_returns_true_for_matching_hashes()
    {
        string secret = "some-secret-value-long-enough-to-pass";
        string hash = RefreshTokens.Hash(secret);

        Assert.True(RefreshTokens.HashEquals(hash, hash));
    }

    [Fact]
    public void HashEquals_returns_false_for_different_hashes()
    {
        string hash1 = RefreshTokens.Hash("secret-one-long-enough-to-pass-validation");
        string hash2 = RefreshTokens.Hash("secret-two-long-enough-to-pass-validation");

        Assert.False(RefreshTokens.HashEquals(hash1, hash2));
    }

    [Fact]
    public void HashEquals_returns_false_for_null_stored_hash()
    {
        Assert.False(RefreshTokens.HashEquals(null, "some-hash"));
    }

    [Fact]
    public void Roundtrip_hash_verification()
    {
        Guid sessionId = Guid.NewGuid();
        (string token, string storedHash) = RefreshTokens.Create(sessionId);

        bool parsed = RefreshTokens.TryParse(token, out _, out string secret);
        Assert.True(parsed);
        string candidateHash = RefreshTokens.Hash(secret);

        Assert.True(RefreshTokens.HashEquals(storedHash, candidateHash));
    }
}
