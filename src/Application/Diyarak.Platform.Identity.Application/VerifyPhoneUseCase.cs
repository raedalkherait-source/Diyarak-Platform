using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

public sealed record PhoneSignInResult(
    Guid UserId,
    bool IsNewUser,
    IssuedAccessToken AccessToken,
    IssuedRefreshToken? RefreshToken = null);

public sealed class VerifyPhoneUseCase
{
    private readonly IPhoneVerificationChallengeRepository _challenges;
    private readonly IPhoneAccountRepository _accounts;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAccessTokenIssuer _tokenIssuer;
    private readonly TimeProvider _timeProvider;
    private readonly IUserSessionRepository? _sessions;
    private readonly IPhoneTransferRepository? _transfers;

    public VerifyPhoneUseCase(
        IPhoneVerificationChallengeRepository challenges,
        IPhoneAccountRepository accounts,
        IIdentityUnitOfWork unitOfWork,
        IAccessTokenIssuer tokenIssuer,
        TimeProvider timeProvider,
        IUserSessionRepository? sessions = null,
        IPhoneTransferRepository? transfers = null)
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

    public async Task<Result<PhoneSignInResult>> ExecuteAsync(
        string? phoneNumber,
        string? code,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        Result<PhoneNumber> entered = await PhoneCodeCheck.EnterAsync(_challenges, _unitOfWork, phoneNumber, code, now, cancellationToken);
        if (!entered.IsSuccess)
            return Result.Failure<PhoneSignInResult>(entered.Error);

        PhoneNumber phone = entered.Value;
        PhoneAccount? account = await _accounts.FindAsync(phone, cancellationToken);
        if (account is not null)
        {
            if (_transfers is not null)
                await _transfers.StopAsync(account.UserId, cancellationToken);
        }
        else if (_transfers is not null && await _transfers.FindForNumberAsync(phone, cancellationToken) is { } transfer && now < transfer.ExpiresAt)
        {
            if (now < transfer.ReadyAt)
            {
                // Signing up would take the number that the account is waiting for.
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<PhoneSignInResult>(PhoneAuthenticationErrors.TransferWaiting);
            }

            account = await TakeOverAsync(transfer, now, cancellationToken);
        }

        bool isNewUser = account is null;

        if (account is null)
        {
            account = new PhoneAccount(phone, Guid.NewGuid(), now);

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
            return Result.Failure<PhoneSignInResult>(
                PhoneAuthenticationErrors.ConcurrentModification);
        }

        return Result.Success(
            new PhoneSignInResult(
                account.UserId,
                isNewUser,
                _tokenIssuer.Issue(account.UserId, session?.SessionId),
                session?.Token));
    }

    /// <summary>Stages the move of an account whose transfer nobody stopped, and signs out what is left of its devices.</summary>
    private async Task<PhoneAccount?> TakeOverAsync(PhoneTransfer transfer, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await _accounts.FindByUserAsync(transfer.UserId, cancellationToken) is not { } account)
            return null;

        await _accounts.ChangeNumberAsync(account, transfer.NewNumber, cancellationToken);
        await _transfers!.CompleteAsync(transfer, cancellationToken);
        if (_sessions is not null)
            await PhoneChange.EndSessionsAsync(_sessions, account.UserId, except: null, now, cancellationToken);
        return account.WithNumber(transfer.NewNumber);
    }
}
