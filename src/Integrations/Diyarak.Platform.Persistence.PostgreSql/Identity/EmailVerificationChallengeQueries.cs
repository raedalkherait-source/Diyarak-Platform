namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal static class EmailVerificationChallengeQueries
{
    /// <summary>Codes that were sent to email addresses without an account and that nobody used (ADR-0123).</summary>
    internal static IQueryable<EmailVerificationChallengeRecord> UnusedByNewAddresses(
        this IQueryable<EmailVerificationChallengeRecord> codes,
        PlatformDbContext context) =>
        codes.Where(code =>
            !code.DeliveryFailed &&
            !code.AddressRefused &&
            code.ConsumedAt == null &&
            !context.EmailAccounts.Any(account => account.Email == code.Email));
}
