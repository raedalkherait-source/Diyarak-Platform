using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

public sealed record EmailSignInResult(
    Guid UserId,
    bool IsNewUser,
    IssuedAccessToken AccessToken,
    IssuedRefreshToken? RefreshToken = null);

public sealed class VerifyEmailUseCase
{
    private readonly IEmailVerificationChallengeRepository _challenges;
    private readonly IEmailAccountRepository _accounts;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAccessTokenIssuer _tokenIssuer;
    private readonly TimeProvider _timeProvider;
    private readonly IUserSessionRepository? _sessions;
    private readonly IEmailTransferRepository? _transfers;

    public VerifyEmailUseCase(
        IEmailVerificationChallengeRepository challenges,
        IEmailAccountRepository accounts,
        IIdentityUnitOfWork unitOfWork,
        IAccessTokenIssuer tokenIssuer,
        TimeProvider timeProvider,
        IUserSessionRepository? sessions = null,
        IEmailTransferRepository? transfers = null)
    {
        _sessions = sessions;
        _transfers = transfers;
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tokenIssuer);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _challenges = challenges;
        _accounts = accounts;
        _unitOfWork = unitOfWork;
        _tokenIssuer = tokenIssuer;
        _timeProvider = timeProvider;
    }

    public async Task<Result<EmailSignInResult>> ExecuteAsync(
        string? enteredEmail,
        string? code,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        Result<EmailAddress> entered = await EmailCodeCheck.EnterAsync(_challenges, _unitOfWork, enteredEmail, code, now, cancellationToken);
        if (!entered.IsSuccess)
            return Result.Failure<EmailSignInResult>(entered.Error);

        EmailAddress email = entered.Value;
        EmailAccount? account = await _accounts.FindAsync(email, cancellationToken);
        if (account is not null)
        {
            if (_transfers is not null)
                await _transfers.StopAsync(account.UserId, cancellationToken);
        }
        else if (_transfers is not null && await _transfers.FindForEmailAsync(email, cancellationToken) is { } transfer && now < transfer.ExpiresAt)
        {
            if (now < transfer.ReadyAt)
            {
                // Signing up would take the address that the account is waiting for.
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<EmailSignInResult>(EmailAuthenticationErrors.TransferWaiting);
            }

            account = await TakeOverAsync(transfer, now, cancellationToken);
        }

        bool isNewUser = account is null;

        if (account is null)
        {
            account = new EmailAccount(email, Guid.NewGuid(), now);

            await _accounts.AddAsync(
                account,
                new ExternalIdentity(
                    _tokenIssuer.Issuer,
                    account.UserId.ToString("D")),
                cancellationToken);
        }

        // The session is committed together with the consumed challenge and any new account.
        (IssuedRefreshToken Token, Guid SessionId)? session = _sessions is null
            ? null
            : await UserSessions.StartAsync(_sessions, account.UserId, now, SessionDevice.FromUserAgent(userAgent), cancellationToken);

        if (!await _unitOfWork.SaveChangesAsync(cancellationToken))
        {
            return Result.Failure<EmailSignInResult>(
                EmailAuthenticationErrors.ConcurrentModification);
        }

        return Result.Success(
            new EmailSignInResult(
                account.UserId,
                isNewUser,
                _tokenIssuer.Issue(account.UserId, session?.SessionId),
                session?.Token));
    }

    /// <summary>Stages the move of an account whose transfer nobody stopped, and signs out what is left of its devices.</summary>
    private async Task<EmailAccount?> TakeOverAsync(EmailTransfer transfer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await _accounts.FindByUserAsync(transfer.UserId, cancellationToken) is not { } account)
            return null;

        await _accounts.ChangeEmailAsync(account, transfer.NewEmail, cancellationToken);
        await _transfers!.CompleteAsync(transfer, cancellationToken);
        if (_sessions is not null)
            await EmailChange.EndSessionsAsync(_sessions, account.UserId, except: null, now, cancellationToken);
        return account.WithEmail(transfer.NewEmail);
    }
}
