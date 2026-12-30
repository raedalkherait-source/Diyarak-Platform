using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Diyarak.Api.SavedSearchAlerts;

/// <summary>
/// What a link in an alert carries: whose alerts to stop, and proof that this server wrote it (ADR-0291). It works for as long as
/// the signing key stays, because somebody may stop the alerts from an old message, and it can do nothing else.
/// </summary>
internal sealed class AlertStopTokens
{
    private const int UserBytes = 16;

    private readonly byte[] _key;

    /// <param name="secret">The key that signs sessions. This one is derived from it, so neither can stand in for the other.</param>
    public AlertStopTokens(byte[] secret) =>
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, HMACSHA256.HashSizeInBytes, info: Encoding.UTF8.GetBytes("diyarak/stop-saved-search-alerts/1"));

    public string For(Guid userId)
    {
        byte[] user = userId.ToByteArray(bigEndian: true);
        return Base64Url.EncodeToString([.. user, .. HMACSHA256.HashData(_key, user)]);
    }

    /// <returns>The user, or <c>null</c> when this server did not write the token.</returns>
    public Guid? Read(string? token)
    {
        if (token is not { Length: 64 } || !Base64Url.IsValid(token))
            return null;

        byte[] bytes = Base64Url.DecodeFromChars(token);
        if (bytes.Length != UserBytes + HMACSHA256.HashSizeInBytes)
            return null;

        byte[] user = bytes[..UserBytes];
        return CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(_key, user), bytes.AsSpan(UserBytes)) ? new Guid(user, bigEndian: true) : null;
    }
}
