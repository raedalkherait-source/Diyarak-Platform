using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>
/// Thrown by an <see cref="IOtpSender"/> when the code could not be delivered. The message must
/// never contain the code, the email address or provider credentials.
/// </summary>
public sealed class OtpDeliveryException : Exception
{
    public OtpDeliveryException(string message)
        : base(message)
    {
    }

    public OtpDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>The address is at fault, not the server: it refused this recipient for good.</summary>
    public bool RecipientRefused { get; init; }

    /// <summary>The message certainly did not go out, and the same one may be taken later (ADR-0297).</summary>
    public bool MayPass { get; init; }

    public OtpDeliveryException()
    {
    }
}

/// <summary>Delivers a one-time code to an email address (email, WhatsApp, ...).</summary>
public interface IOtpSender
{
    public Task SendAsync(
        EmailAddress email,
        string code,
        CancellationToken cancellationToken = default);
}

/// <summary>Issues platform access tokens for internal users.</summary>
public interface IAccessTokenIssuer
{
    /// <summary>The <c>iss</c> value written into issued tokens.</summary>
    public string Issuer { get; }

    /// <param name="userId">The signed-in user, written as the <c>sub</c> claim.</param>
    /// <param name="sessionId">The session the token belongs to, written as the <c>sid</c> claim (ADR-0098).</param>
    public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null);
}

public sealed record IssuedAccessToken(
    string Value,
    DateTimeOffset ExpiresAt);

public interface IEmailVerificationChallengeRepository
{
    public Task AddAsync(
        EmailVerificationChallenge challenge,
        CancellationToken cancellationToken = default);

    /// <summary>The challenges issued to the email address since then, newest first.</summary>
    public Task<IReadOnlyList<EmailVerificationChallenge>> GetIssuedSinceAsync(
        EmailAddress email,
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    public Task<int> CountIssuedSinceAsync(
        EmailAddress email,
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the codes sent since then that nobody used, to email addresses without an account.
    /// Codes no provider took are left out: they cost nothing.
    /// </summary>
    public Task<int> CountUnusedByNewAddressesSinceAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    public Task UpdateAsync(
        EmailVerificationChallenge challenge,
        CancellationToken cancellationToken = default);
}

public interface IEmailAccountRepository
{
    public Task<EmailAccount?> FindAsync(
        EmailAddress email,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages a new email account together with the external identity mapping that lets
    /// platform-issued tokens resolve to the account's user.
    /// </summary>
    public Task AddAsync(
        EmailAccount account,
        ExternalIdentity tokenIdentity,
        CancellationToken cancellationToken = default);

    public Task<EmailAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages another address for the account, also where the user shows the old one as the account's
    /// address to visitors (ADR-0269).
    /// </summary>
    public Task ChangeEmailAsync(EmailAccount account, EmailAddress newEmail, CancellationToken cancellationToken = default);
}

/// <summary>Accounts that wait to be opened with another address (ADR-0270).</summary>
public interface IEmailTransferRepository
{
    public Task<EmailTransfer?> FindForEmailAsync(EmailAddress newEmail, CancellationToken cancellationToken = default);

    /// <summary>Stages the end of a transfer that takes place; the commit fails when it was stopped meanwhile.</summary>
    public Task CompleteAsync(EmailTransfer transfer, CancellationToken cancellationToken = default);

    /// <summary>Ends the transfer of an account that is in use, at once.</summary>
    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Addresses that the server's settings give a role to, which a change here would leave behind (ADR-0269).</summary>
public interface IReservedEmails
{
    public bool Contains(EmailAddress email);
}

/// <summary>Tells whoever holds an account's old address that it changed.</summary>
public interface IEmailChangeNotifier
{
    /// <summary>Does not fail: the address has changed already.</summary>
    public Task NotifyAsync(EmailAddress oldEmail);
}

/// <summary>Commits staged identity changes atomically.</summary>
public interface IIdentityUnitOfWork
{
    /// <returns><c>false</c> when a concurrent change (unique or concurrency conflict) prevented the commit.</returns>
    public Task<bool> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs the operation in a transaction, while others for the same email address wait, and undoes it
    /// when it fails (ADR-0133). It may run again after a lost connection.
    /// </summary>
    public Task<Result<T>> ExecuteAloneAsync<T>(
        EmailAddress email,
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default);
}
