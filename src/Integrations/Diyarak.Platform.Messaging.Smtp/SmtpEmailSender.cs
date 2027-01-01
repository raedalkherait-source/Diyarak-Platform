using System.Net;
using System.Net.Sockets;
using System.Text;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Utils;

namespace Diyarak.Platform.Messaging.Smtp;

/// <summary>
/// Hands one-time codes and notices to a mail server (ADR-0290). Every message has a connection of its own, and none is
/// tried twice: a server that did not answer may still have taken the message.
/// </summary>
public sealed class SmtpEmailSender : IOtpSender
{
    private readonly SmtpOptions _options;
    private readonly SendingAllowance? _allowance;

    public SmtpEmailSender(SmtpOptions options, SendingAllowance? allowance = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _allowance = allowance;
    }

    public Task SendAsync(EmailAddress email, string code, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return SendAsync(email, CodeMessage(code), cancellationToken);
    }

    public async Task SendAsync(EmailAddress email, EmailMessage message, CancellationToken cancellationToken = default)
    {
        SmtpOutcome outcome = await TryAsync(email, message, cancellationToken);
        if (outcome.Failure is not { } failure)
            return;

        string text = $"The mail server did not take a message: {failure}.";
        throw outcome.Exception is null
            ? new OtpDeliveryException(text) { RecipientRefused = failure == SmtpFailure.RecipientRefused, MayPass = outcome.MayPass }
            : new OtpDeliveryException(text, outcome.Exception) { MayPass = outcome.MayPass };
    }

    /// <summary>The subject starts with the code, so a notification on the phone shows it.</summary>
    public static EmailMessage CodeMessage(string code) =>
        new(
            $"{code} رمز الدخول إلى ديارك",
            "هذا رمزك في ديارك، ويصلح لدقائق ولمرة واحدة.\nلا تعطه لأحد، ولن نطلبه منك أبداً. إن لم تطلبه أنت فتجاهل هذه الرسالة.",
            Code: code);

    /// <summary>Like <see cref="SendAsync(EmailAddress, EmailMessage, CancellationToken)"/>, but says how it went instead of failing.</summary>
    public async Task<SmtpOutcome> TryAsync(EmailAddress email, EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(message);

        using MimeMessage mail = Build(email, message);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        using var client = new SmtpClient
        {
            LocalDomain = Domain,
            // As HttpClient does: a revocation list that cannot be loaded must not stop the codes. The certificate itself is checked.
            CheckCertificateRevocation = false,
        };

        // From then on a connection that breaks leaves open whether the server has the message.
        bool handedOver = false;
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, SocketOptions, timeout.Token);
            if (!string.IsNullOrWhiteSpace(_options.Username))
                await client.AuthenticateAsync(new NetworkCredential(_options.Username, _options.Password), timeout.Token);

            handedOver = true;
            await client.SendAsync(new SmtpSendRequest(mail), timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested && Explain(exception) is not null)
        {
            SmtpOutcome outcome = Explain(exception)!;
            return outcome with
            {
                MayPass = outcome.Failure switch
                {
                    SmtpFailure.RecipientRefused => false,
                    SmtpFailure.MessageRefused => exception is SmtpCommandException { StatusCode: < (SmtpStatusCode)500 },
                    SmtpFailure.NoConnection or SmtpFailure.TimedOut => !handedOver,
                    _ => true,
                },
            };
        }

        _allowance?.Record();
        try
        {
            await client.DisconnectAsync(quit: true, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested && Explain(exception) is not null)
        {
            // The server has the message already.
        }

        return new SmtpOutcome(null);
    }

    private string Domain => _options.From[(_options.From.LastIndexOf('@') + 1)..];

    private SecureSocketOptions SocketOptions => _options.Security switch
    {
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.Tls => SecureSocketOptions.SslOnConnect,
        SmtpSecurity.None => SecureSocketOptions.None,
        _ => throw new InvalidOperationException("The mail server's security is not configured."),
    };

    private static SmtpOutcome? Explain(Exception exception) => exception switch
    {
        // 5.7 is about what the sender may do, such as "relaying denied", and would hold for every address (ADR-0302).
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted, StatusCode: >= (SmtpStatusCode)500 } refused
            when refused.ResponseText?.StartsWith("5.7.", StringComparison.Ordinal) == true => Refused(SmtpFailure.SenderRefused, refused),
        // Below 500 the server means "not now", which says nothing about the address.
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted, StatusCode: >= (SmtpStatusCode)500 } refused => Refused(SmtpFailure.RecipientRefused, refused),
        SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } refused => Refused(SmtpFailure.SenderRefused, refused),
        SmtpCommandException refused => Refused(SmtpFailure.MessageRefused, refused),
        AuthenticationException refused => new SmtpOutcome(SmtpFailure.SignInRefused, refused.Message),
        ServiceNotAuthenticatedException => new SmtpOutcome(SmtpFailure.SignInRefused, Exception: exception),
        SslHandshakeException => new SmtpOutcome(SmtpFailure.NotSecure, Exception: exception),
        // The server offers no STARTTLS, or no way to sign in.
        NotSupportedException => new SmtpOutcome(SmtpFailure.NotSecure, Exception: exception),
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain } => new SmtpOutcome(SmtpFailure.HostNotFound, Exception: exception),
        OperationCanceledException or TimeoutException => new SmtpOutcome(SmtpFailure.TimedOut, Exception: exception),
        SocketException or IOException or SmtpProtocolException => new SmtpOutcome(SmtpFailure.NoConnection, Exception: exception),
        _ => null,
    };

    private static SmtpOutcome Refused(SmtpFailure failure, SmtpCommandException refused) =>
        new(failure, $"{(int)refused.StatusCode} {refused.ResponseText}");

    internal MimeMessage Build(EmailAddress email, EmailMessage message)
    {
        var mail = new MimeMessage
        {
            Subject = message.Subject,
            MessageId = MimeUtils.GenerateMessageId(Domain),
            Body = new BodyBuilder { TextBody = $"{message.PlainText}\n", HtmlBody = Html(message) }.ToMessageBody(),
        };
        mail.From.Add(new MailboxAddress(_options.FromName, _options.From));
        mail.To.Add(new MailboxAddress(string.Empty, email.Value));
        // No absence note comes back.
        mail.Headers.Add("Auto-Submitted", "auto-generated");
        if (message.Stop is { } stop)
        {
            mail.Headers.Add(HeaderId.ListUnsubscribe, $"<{stop.OneClick.AbsoluteUri}>");
            mail.Headers.Add(HeaderId.ListUnsubscribePost, "List-Unsubscribe=One-Click");
        }

        return mail;
    }

    private static string Html(EmailMessage message)
    {
        var html = new StringBuilder(
            "<!DOCTYPE html><html lang=\"ar\" dir=\"rtl\"><body style=\"margin:0;padding:24px;font:16px/1.8 sans-serif;color:#1c1917;background:#ffffff\">");
        if (message.Code is { } code)
            html.Append("<p dir=\"ltr\" style=\"margin:0 0 16px;font-size:32px;font-weight:bold;letter-spacing:6px;text-align:right\">").Append(WebUtility.HtmlEncode(code)).Append("</p>");

        foreach (string line in message.Text.Split('\n'))
            html.Append("<p style=\"margin:0 0 16px\">").Append(WebUtility.HtmlEncode(line)).Append("</p>");

        if (message.Link is { } link)
        {
            string address = WebUtility.HtmlEncode(link.AbsoluteUri);
            html.Append("<p dir=\"ltr\" style=\"margin:0;text-align:right\"><a href=\"").Append(address).Append("\">").Append(address).Append("</a></p>");
        }

        if (message.Stop is { } stop)
        {
            html.Append("<p style=\"margin:24px 0 0;font-size:14px\"><a style=\"color:#57534e\" href=\"").Append(WebUtility.HtmlEncode(stop.Page.AbsoluteUri)).Append("\">")
                .Append(EmailStop.Label).Append("</a></p>");
        }

        return html.Append("</body></html>").ToString();
    }
}
