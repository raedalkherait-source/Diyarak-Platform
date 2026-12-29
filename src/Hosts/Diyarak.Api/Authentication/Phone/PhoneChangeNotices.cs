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

/// <summary>What the old number of an account is told (ADR-0269).</summary>
internal static class PhoneChangeNotice
{
    internal static string Text(Uri? portalUrl)
    {
        const string text = "ديارك: تغيّر رقم حسابك، ولم يعد هذا الرقم يفتحه. إن لم تغيّره أنت فتواصل معنا";
        return portalUrl is { IsAbsoluteUri: true } ? $"{text}:\n{new Uri(portalUrl, "/contact")}" : $"{text}.";
    }
}

internal sealed partial class SmsPhoneChangeNotifier(
    SmsGateway gateway,
    OwnerNoticeOptions options,
    ILogger<SmsPhoneChangeNotifier> logger) : IPhoneChangeNotifier
{
    public async Task NotifyAsync(PhoneNumber oldNumber)
    {
        if (!gateway.SupportsText)
        {
            LogNotSupported(logger);
            return;
        }

        try
        {
            await gateway.SendTextAsync(oldNumber, PhoneChangeNotice.Text(options.PortalUrl), CancellationToken.None);
        }
        catch (OtpDeliveryException exception)
        {
            // Its message never carries the number.
            LogNotSent(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account's number changed, but no SMS provider takes the text that tells the old number.")]
    private static partial void LogNotSupported(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An account's number changed, but the old number could not be told.")]
    private static partial void LogNotSent(ILogger logger, Exception exception);
}

/// <summary>Development stand-in: writes the message to the log instead of sending an SMS.</summary>
internal sealed partial class LogPhoneChangeNotifier(OwnerNoticeOptions options, ILogger<LogPhoneChangeNotifier> logger) : IPhoneChangeNotifier
{
    public Task NotifyAsync(PhoneNumber oldNumber)
    {
        ArgumentNullException.ThrowIfNull(oldNumber);
        LogNotice(logger, oldNumber.Value, PhoneChangeNotice.Text(options.PortalUrl));
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: notice for {Phone}: {Message}")]
    private static partial void LogNotice(ILogger logger, string phone, string message);
}
