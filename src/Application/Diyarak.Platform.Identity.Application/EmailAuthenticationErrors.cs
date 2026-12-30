using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Platform.Identity.Application;

public static class EmailAuthenticationErrors
{
    public static Error InvalidEmail { get; } =
        Error.Validation(
            "identity.email.invalid_email",
            "This is not an email address, such as name@example.com.");

    public static Error AddressRefused { get; } =
        Error.Validation(
            "identity.email.address_refused",
            "The mail server does not deliver to this address. Check its spelling.");

    public static Error InvalidCodeFormat { get; } =
        Error.Validation(
            "identity.email.invalid_code_format",
            $"The verification code must be {EmailVerificationCode.Length} digits.");

    public static Error TooManyRequests { get; } =
        Error.Conflict(
            "identity.email.too_many_requests",
            "Too many verification codes were requested for this email address. Try again later.");

    public static Error DailyLimitReached { get; } =
        Error.Conflict(
            "identity.email.daily_limit_reached",
            "This email address was sent the most verification codes allowed in a day. Try again tomorrow.");

    public static Error NewAddressesPaused { get; } =
        Error.Failure(
            "identity.email.new_addresses_paused",
            "Verification codes for new email addresses are paused because too many went unused. Try again in an hour.");

    public static Error VerificationFailed { get; } =
        Error.Validation(
            "identity.email.verification_failed",
            "The verification code is invalid or has expired. Request a new code.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict(
            "identity.email.concurrent_modification",
            "The verification could not be completed because of a concurrent request. Try again.");

    public static Error NoAccount { get; } =
        Error.NotFound(
            "identity.email.no_account",
            "This account does not sign in with an email address.");

    public static Error SameEmail { get; } =
        Error.Validation(
            "identity.email.same_address",
            "This is the account's email address already.");

    public static Error EmailTaken { get; } =
        Error.Conflict(
            "identity.email.email_taken",
            "Another account signs in with this email address.");

    public static Error ReservedEmail { get; } =
        Error.Conflict(
            "identity.email.reserved_address",
            "The account's email address is an administrator's in the server's settings. Change it there first.");

    public static Error TransferWaiting { get; } =
        Error.Conflict(
            "identity.email.transfer_waiting",
            "An account is being moved to this email address. It opens a week after the move was started.");

    public static Error DeliveryFailed { get; } =
        Error.Failure(
            "identity.email.delivery_failed",
            "The verification code could not be sent right now. Try again in a few minutes.");
}
