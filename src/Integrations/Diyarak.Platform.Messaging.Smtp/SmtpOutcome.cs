namespace Diyarak.Platform.Messaging.Smtp;

/// <summary>Where sending a message stopped.</summary>
public enum SmtpFailure
{
    HostNotFound = 1,
    NoConnection = 2,
    NotSecure = 3,
    SignInRefused = 4,
    SenderRefused = 5,
    RecipientRefused = 6,
    MessageRefused = 7,
    TimedOut = 8,
}

/// <summary>How sending a message went.</summary>
/// <param name="Failure">Null once the mail server took the message. That says nothing about its arrival.</param>
/// <param name="Answer">
/// What the server answered when it refused. It can hold the recipient's address, so it never goes to a log.
/// </param>
/// <param name="Exception">What went wrong with the connection. It never holds an address or a password.</param>
/// <param name="MayPass">
/// The server certainly does not have the message, and the cause is neither the message nor its recipient, or the server said "not now".
/// </param>
public sealed record SmtpOutcome(SmtpFailure? Failure, string? Answer = null, Exception? Exception = null, bool MayPass = false);
