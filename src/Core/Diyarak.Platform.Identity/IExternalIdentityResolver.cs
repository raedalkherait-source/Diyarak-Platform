namespace Diyarak.Platform.Identity;

public interface IExternalIdentityResolver
{
    /// <summary>
    /// Returns the user of an identity, or <see langword="null"/> when there is none or when
    /// <paramref name="sessionId"/> names a session that was signed out (ADR-0162).
    /// </summary>
    public Task<Guid?> ResolveUserIdAsync(
        ExternalIdentity identity,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default);
}
