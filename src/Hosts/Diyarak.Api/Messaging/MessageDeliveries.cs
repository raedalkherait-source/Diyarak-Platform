using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Smtp;

namespace Diyarak.Api.Messaging;

/// <summary>Sends messages that can wait for a later run (ADR-0297).</summary>
internal static partial class MessageDeliveries
{
    /// <summary>
    /// Fails, like <see cref="SmtpEmailSender.SendAsync(EmailAddress, EmailMessage, CancellationToken)"/>, only when the server may have the
    /// message or refused it for good: neither is to be tried again.
    /// </summary>
    internal static async Task<MessageDelivery> DeliverAsync(
        this SmtpEmailSender sender, EmailAddress email, EmailMessage message, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendAsync(email, message, cancellationToken);
            return MessageDelivery.Sent;
        }
        catch (OtpDeliveryException exception) when (exception.RecipientRefused)
        {
            return MessageDelivery.Unreachable;
        }
        catch (OtpDeliveryException exception) when (exception.MayPass)
        {
            LogDeferred(logger, exception);
            return MessageDelivery.Deferred;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A message did not go out and waits for a later run.")]
    private static partial void LogDeferred(ILogger logger, Exception exception);
}
