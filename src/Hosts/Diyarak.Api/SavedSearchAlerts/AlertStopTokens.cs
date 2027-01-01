using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Diyarak.Api.SavedSearchAlerts;

/// <summary>Messages that a link in them stops.</summary>
internal enum StoppableEmail
{
    /// <summary>Alerts for saved searches (ADR-0291).</summary>
    SavedSearchAlerts,

    /// <summary>New reviews of the reader's page (ADR-0326).</summary>
    Reviews,
}

/// <summary>
/// What a link in such a message carries: whose messages to stop, and proof that this server wrote it (ADR-0291). It works for as long as
/// the signing key stays, because somebody may stop the alerts from an old message, and it can do nothing else.
/// </summary>
internal sealed class AlertStopTokens
{
    private const int UserBytes = 16;

    // One for each, so that a link stops only what its message is about.
    private readonly byte[] _alerts;
    private readonly byte[] _reviews;

    /// <param name="secret">The key that signs sessions. These are derived from it, so none can stand in for another.</param>
    public AlertStopTokens(byte[] secret)
    {
        _alerts = Derive("diyarak/stop-saved-search-alerts/1");
        _reviews = Derive("diyarak/stop-review-emails/1");

        byte[] Derive(string purpose) =>
            HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, HMACSHA256.HashSizeInBytes, info: Encoding.UTF8.GetBytes(purpose));
    }

    public string For(Guid userId, StoppableEmail email = StoppableEmail.SavedSearchAlerts)
    {
        byte[] user = userId.ToByteArray(bigEndian: true);
        return Base64Url.EncodeToString([.. user, .. HMACSHA256.HashData(Key(email), user)]);
    }

    /// <returns>The user, or <c>null</c> when this server did not write the token.</returns>
    public Guid? Read(string? token, StoppableEmail email = StoppableEmail.SavedSearchAlerts)
    {
        if (token is not { Length: 64 } || !Base64Url.IsValid(token))
            return null;

        byte[] bytes = Base64Url.DecodeFromChars(token);
        if (bytes.Length != UserBytes + HMACSHA256.HashSizeInBytes)
            return null;

        byte[] user = bytes[..UserBytes];
        return CryptographicOperations.FixedTimeEquals(HMACSHA256.HashData(Key(email), user), bytes.AsSpan(UserBytes)) ? new Guid(user, bigEndian: true) : null;
    }

    private byte[] Key(StoppableEmail email) => email == StoppableEmail.Reviews ? _reviews : _alerts;
}
