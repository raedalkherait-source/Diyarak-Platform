using Diyarak.Api.Messaging;
using Diyarak.Api.OwnerNotices;
using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Identity.Application;

namespace Diyarak.Api.Authentication.Phone;

/// <summary>Administrators are known by the numbers in the server's settings (ADR-0107).</summary>
internal sealed class AdministratorPhoneNumbers(IConfiguredModerators administrators) : IReservedPhoneNumbers
{
    public bool Contains(PhoneNumber phoneNumber) => administrators.Contains(phoneNumber);
}

/// <summary>What the old number of an account is told (ADR-0269, ADR-0270).</summary>
internal static class PhoneChangeNotice
{
    internal static string Text(Uri? portalUrl) =>
        WithLink("ديارك: تغيّر رقم حسابك، ولم يعد هذا الرقم يفتحه. إن لم تغيّره أنت فتواصل معنا", portalUrl, "/contact");

    internal static string TransferText(Uri? portalUrl) =>
        WithLink("ديارك: طُلب نقل حسابك إلى رقم آخر بعد أسبوع. إن لم تطلب ذلك فادخل إلى حسابك ليتوقف النقل", portalUrl, "/login");

    private static string WithLink(string text, Uri? portalUrl, string path) =>
        portalUrl is { IsAbsoluteUri: true } ? $"{text}:\n{new Uri(portalUrl, path)}" : $"{text}.";
}

internal sealed partial class SmsPhoneChangeNotifier(
    SmsGateway gateway,
    OwnerNoticeOptions options,
    ILogger<SmsPhoneChangeNotifier> logger) : IPhoneChangeNotifier, IAccountTransferNotifier
{
    public Task NotifyAsync(PhoneNumber oldNumber) => SendAsync(oldNumber, PhoneChangeNotice.Text(options.PortalUrl));

    public Task NotifyStartedAsync(PhoneNumber oldNumber) => SendAsync(oldNumber, PhoneChangeNotice.TransferText(options.PortalUrl));

    private async Task SendAsync(PhoneNumber oldNumber, string text)
    {
        if (!gateway.SupportsText)
        {
            LogNotSupported(logger);
            return;
        }

        try
        {
            await gateway.SendTextAsync(oldNumber, text, CancellationToken.None);
        }
        catch (OtpDeliveryException exception)
        {
            // Its message never carries the number.
            LogNotSent(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account's number changes, but no SMS provider takes the text that tells the old number.")]
    private static partial void LogNotSupported(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account's number changes, but the old number could not be told.")]
    private static partial void LogNotSent(ILogger logger, Exception exception);
}

/// <summary>Development stand-in: writes the message to the log instead of sending an SMS.</summary>
internal sealed partial class LogPhoneChangeNotifier(OwnerNoticeOptions options, ILogger<LogPhoneChangeNotifier> logger) : IPhoneChangeNotifier, IAccountTransferNotifier
{
    public Task NotifyAsync(PhoneNumber oldNumber) => WriteAsync(oldNumber, PhoneChangeNotice.Text(options.PortalUrl));

    public Task NotifyStartedAsync(PhoneNumber oldNumber) => WriteAsync(oldNumber, PhoneChangeNotice.TransferText(options.PortalUrl));

    private Task WriteAsync(PhoneNumber oldNumber, string text)
    {
        ArgumentNullException.ThrowIfNull(oldNumber);
        LogNotice(logger, oldNumber.Value, text);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: notice for {Phone}: {Message}")]
    private static partial void LogNotice(ILogger logger, string phone, string message);
}
