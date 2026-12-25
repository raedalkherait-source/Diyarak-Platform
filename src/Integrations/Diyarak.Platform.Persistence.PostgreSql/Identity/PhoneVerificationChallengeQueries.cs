namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal static class PhoneVerificationChallengeQueries
{
    /// <summary>Codes that were sent to phone numbers without an account and that nobody used (ADR-0123).</summary>
    internal static IQueryable<PhoneVerificationChallengeRecord> UnusedByNewNumbers(
        this IQueryable<PhoneVerificationChallengeRecord> codes,
        PlatformDbContext context) =>
        codes.Where(code =>
            !code.DeliveryFailed &&
            code.ConsumedAt == null &&
            !context.PhoneAccounts.Any(account => account.PhoneNumber == code.PhoneNumber));
}
