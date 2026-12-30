using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Smtp;

namespace Diyarak.Api.Authentication.Email;

/// <summary>Administrators are known by the addresses in the server's settings (ADR-0107).</summary>
internal sealed class AdministratorEmails(IConfiguredModerators administrators) : IReservedEmails
{
    public bool Contains(EmailAddress email) => administrators.Contains(email);
}

/// <summary>What the old address of an account is told (ADR-0269, ADR-0270).</summary>
internal static class EmailChangeNotice
{
    internal static EmailMessage Changed(Uri? portalUrl) =>
        new("تغيّر بريد حسابك", "تغيّر بريد حسابك، ولم يعد هذا البريد يفتحه. إن لم تغيّره أنت فتواصل معنا.", Link(portalUrl, "/contact"));

    internal static EmailMessage TransferStarted(Uri? portalUrl) =>
        new("طُلب نقل حسابك إلى بريد آخر", "طُلب نقل حسابك إلى بريد آخر بعد أسبوع. إن لم تطلب ذلك فادخل إلى حسابك ليتوقف النقل.", Link(portalUrl, "/login"));

    private static Uri? Link(Uri? portalUrl, string path) =>
        portalUrl is { IsAbsoluteUri: true } ? new Uri(portalUrl, path) : null;
}

internal sealed partial class SmtpEmailChangeNotifier(
    SmtpEmailSender sender,
    OwnerNoticeOptions options,
    ILogger<SmtpEmailChangeNotifier> logger) : IEmailChangeNotifier, IAccountTransferNotifier
{
    public Task NotifyAsync(EmailAddress oldEmail) => SendAsync(oldEmail, EmailChangeNotice.Changed(options.PortalUrl));

    public Task NotifyStartedAsync(EmailAddress oldEmail) => SendAsync(oldEmail, EmailChangeNotice.TransferStarted(options.PortalUrl));

    private async Task SendAsync(EmailAddress oldEmail, EmailMessage message)
    {
        try
        {
            await sender.SendAsync(oldEmail, message, CancellationToken.None);
        }
        catch (OtpDeliveryException exception)
        {
            // Its message never carries the address.
            LogNotSent(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account's address changes, but the old address could not be told.")]
    private static partial void LogNotSent(ILogger logger, Exception exception);
}

/// <summary>Development stand-in: writes the message to the log instead of sending an email.</summary>
internal sealed partial class LogEmailChangeNotifier(OwnerNoticeOptions options, ILogger<LogEmailChangeNotifier> logger) : IEmailChangeNotifier, IAccountTransferNotifier
{
    public Task NotifyAsync(EmailAddress oldEmail) => WriteAsync(oldEmail, EmailChangeNotice.Changed(options.PortalUrl).PlainText);

    public Task NotifyStartedAsync(EmailAddress oldEmail) => WriteAsync(oldEmail, EmailChangeNotice.TransferStarted(options.PortalUrl).PlainText);

    private Task WriteAsync(EmailAddress oldEmail, string text)
    {
        ArgumentNullException.ThrowIfNull(oldEmail);
        LogNotice(logger, oldEmail.Value, text);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: notice for {Email}: {Message}")]
    private static partial void LogNotice(ILogger logger, string email, string message);
}
