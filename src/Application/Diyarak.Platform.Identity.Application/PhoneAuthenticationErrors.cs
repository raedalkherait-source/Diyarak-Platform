using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Platform.Identity.Application;

public static class PhoneAuthenticationErrors
{
    public static Error InvalidPhoneNumber { get; } =
        Error.Validation(
            "identity.phone.invalid_phone_number",
            "The phone number must use international E.164 format, for example +963912345678.");

    public static Error InvalidCodeFormat { get; } =
        Error.Validation(
            "identity.phone.invalid_code_format",
            $"The verification code must be {PhoneVerificationCode.Length} digits.");

    public static Error TooManyRequests { get; } =
        Error.Conflict(
            "identity.phone.too_many_requests",
            "Too many verification codes were requested for this phone number. Try again later.");

    public static Error DailyLimitReached { get; } =
        Error.Conflict(
            "identity.phone.daily_limit_reached",
            "This phone number was sent the most verification codes allowed in a day. Try again tomorrow.");

    public static Error NewNumbersPaused { get; } =
        Error.Failure(
            "identity.phone.new_numbers_paused",
            "Verification codes for new phone numbers are paused because too many went unused. Try again in an hour.");

    public static Error NewNumbersPausedForTheDay { get; } =
        Error.Failure(
            "identity.phone.new_numbers_paused_day",
            "Verification codes for new phone numbers are paused because too many went unused within a day. Try again tomorrow.");

    public static Error VerificationFailed { get; } =
        Error.Validation(
            "identity.phone.verification_failed",
            "The verification code is invalid or has expired. Request a new code.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict(
            "identity.phone.concurrent_modification",
            "The verification could not be completed because of a concurrent request. Try again.");

    public static Error NoAccount { get; } =
        Error.NotFound(
            "identity.phone.no_account",
            "This account does not sign in with a phone number.");

    public static Error SameNumber { get; } =
        Error.Validation(
            "identity.phone.same_number",
            "This is the account's phone number already.");

    public static Error NumberTaken { get; } =
        Error.Conflict(
            "identity.phone.number_taken",
            "Another account signs in with this phone number.");

    public static Error ReservedNumber { get; } =
        Error.Conflict(
            "identity.phone.reserved_number",
            "The account's phone number is an administrator's in the server's settings. Change it there first.");

    public static Error TransferWaiting { get; } =
        Error.Conflict(
            "identity.phone.transfer_waiting",
            "An account is being moved to this phone number. It opens a week after the move was started.");

    public static Error DeliveryFailed { get; } =
        Error.Failure(
            "identity.phone.delivery_failed",
            "The verification code could not be sent right now. Try again in a few minutes.");
}
