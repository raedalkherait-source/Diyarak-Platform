using Diyarak.Platform.Identity.Application;

namespace Diyarak.Api.Authentication.Email;

/// <summary>
/// Writes one-time codes to the application log. Startup refuses this adapter outside the
/// Development environment; production requires a real email/WhatsApp adapter.
/// </summary>
internal sealed partial class DevelopmentLogOtpSender(
    ILogger<DevelopmentLogOtpSender> logger)
    : IOtpSender
{
    public Task SendAsync(
        EmailAddress email,
        string code,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        LogCode(logger, email.Value, code);
        return Task.CompletedTask;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "DEVELOPMENT ONLY: verification code for {Email} is {Code}")]
    private static partial void LogCode(
        ILogger logger,
        string email,
        string code);
}
