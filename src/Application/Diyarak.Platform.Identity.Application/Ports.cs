using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>
/// Thrown by an <see cref="IOtpSender"/> when the code could not be delivered. The message must
/// never contain the code, the phone number or provider credentials.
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

    public OtpDeliveryException()
    {
    }
}

/// <summary>Delivers a one-time code to a phone number (SMS, WhatsApp, ...).</summary>
public interface IOtpSender
{
    public Task SendAsync(
        PhoneNumber phoneNumber,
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

public interface IPhoneVerificationChallengeRepository
{
    public Task AddAsync(
        PhoneVerificationChallenge challenge,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the most recently issued challenge for the phone number, if any.</summary>
    public Task<PhoneVerificationChallenge?> GetLatestAsync(
        PhoneNumber phoneNumber,
        CancellationToken cancellationToken = default);

    public Task<int> CountIssuedSinceAsync(
        PhoneNumber phoneNumber,
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the codes sent since then that nobody used, to phone numbers without an account.
    /// Codes no provider took are left out: they cost nothing.
    /// </summary>
    public Task<int> CountUnusedByNewNumbersSinceAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default);

    public Task UpdateAsync(
        PhoneVerificationChallenge challenge,
        CancellationToken cancellationToken = default);
}

public interface IPhoneAccountRepository
{
    public Task<PhoneAccount?> FindAsync(
        PhoneNumber phoneNumber,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages a new phone account together with the external identity mapping that lets
    /// platform-issued tokens resolve to the account's user.
    /// </summary>
    public Task AddAsync(
        PhoneAccount account,
        ExternalIdentity tokenIdentity,
        CancellationToken cancellationToken = default);

    public Task<PhoneAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages another number for the account, also where the user shows the old one as the account's
    /// number to visitors (ADR-0269).
    /// </summary>
    public Task ChangeNumberAsync(PhoneAccount account, PhoneNumber newNumber, CancellationToken cancellationToken = default);
}

/// <summary>Accounts that wait to be opened with another number (ADR-0270).</summary>
public interface IPhoneTransferRepository
{
    public Task<PhoneTransfer?> FindForNumberAsync(PhoneNumber newNumber, CancellationToken cancellationToken = default);

    /// <summary>Stages the end of a transfer that takes place; the commit fails when it was stopped meanwhile.</summary>
    public Task CompleteAsync(PhoneTransfer transfer, CancellationToken cancellationToken = default);

    /// <summary>Ends the transfer of an account that is in use, at once.</summary>
    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Numbers that the server's settings give a role to, which a change here would leave behind (ADR-0269).</summary>
public interface IReservedPhoneNumbers
{
    public bool Contains(PhoneNumber phoneNumber);
}

/// <summary>Tells whoever holds an account's old number that it changed.</summary>
public interface IPhoneChangeNotifier
{
    /// <summary>Does not fail: the number has changed already.</summary>
    public Task NotifyAsync(PhoneNumber oldNumber);
}

/// <summary>Commits staged identity changes atomically.</summary>
public interface IIdentityUnitOfWork
{
    /// <returns><c>false</c> when a concurrent change (unique or concurrency conflict) prevented the commit.</returns>
    public Task<bool> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs the operation in a transaction, while others for the same phone number wait, and undoes it
    /// when it fails (ADR-0133). It may run again after a lost connection.
    /// </summary>
    public Task<Result<T>> ExecuteAloneAsync<T>(
        PhoneNumber phoneNumber,
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default);
}
