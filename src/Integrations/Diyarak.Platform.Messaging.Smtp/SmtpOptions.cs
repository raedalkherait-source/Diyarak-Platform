using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Messaging.Smtp;

public enum SmtpSecurity
{
    /// <summary>The connection starts plain and must switch to TLS before anything is said (port 587).</summary>
    StartTls = 1,

    /// <summary>TLS from the first byte (port 465).</summary>
    Tls = 2,

    /// <summary>Development only: a mail server on the same computer.</summary>
    None = 3,
}

/// <summary>The mail server that takes the platform's messages, and who they come from (ADR-0290).</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Messaging:Email";

    public string Host { get; init; } = string.Empty;

    public int Port { get; init; } = 587;

    public SmtpSecurity Security { get; init; } = SmtpSecurity.StartTls;

    public string Username { get; init; } = string.Empty;

    /// <summary>Supply it from a secret store.</summary>
    public string Password { get; init; } = string.Empty;

    /// <summary>The address that messages come from. Most servers take only the mailbox's own.</summary>
    public string From { get; init; } = string.Empty;

    public string FromName { get; init; } = "ديارك";

    /// <summary>For everything from connecting to the server's last answer.</summary>
    public int TimeoutSeconds { get; init; } = 20;

    /// <summary>How many messages the provider lets the mailbox send in 24 hours, or 0 when nobody knows (ADR-0293).</summary>
    public int DailyLimit { get; init; }

    /// <summary>The same for an hour; many providers let a new mailbox send only a few (ADR-0295).</summary>
    public int HourlyLimit { get; init; }

    /// <summary>Throws <see cref="InvalidOperationException"/> describing the first invalid setting.</summary>
    public void Validate(bool allowInsecure)
    {
        if (Uri.CheckHostName(Host) == UriHostNameType.Unknown)
            throw new InvalidOperationException($"{SectionName}:Host must be the name of a mail server.");

        if (Port is < 1 or > 65535)
            throw new InvalidOperationException($"{SectionName}:Port must be between 1 and 65535.");

        if (!Enum.IsDefined(Security) || (Security == SmtpSecurity.None && !allowInsecure))
            throw new InvalidOperationException($"{SectionName}:Security must be StartTls or Tls.");

        if (!EmailAddress.TryCreate(From, out _))
            throw new InvalidOperationException($"{SectionName}:From must be an email address.");

        if (string.IsNullOrWhiteSpace(FromName) || FromName.Any(char.IsControl))
            throw new InvalidOperationException($"{SectionName}:FromName must be a name on one line.");

        if (string.IsNullOrWhiteSpace(Username) != string.IsNullOrWhiteSpace(Password))
            throw new InvalidOperationException($"{SectionName}: Username and Password belong together.");

        if (string.IsNullOrWhiteSpace(Username) && !allowInsecure)
            throw new InvalidOperationException($"{SectionName}:Username and Password are required.");

        if (DailyLimit is not 0 and (< 10 or > 1_000_000))
            throw new InvalidOperationException($"{SectionName}:DailyLimit must be between 10 and 1000000, or 0 when it is not known.");

        if (HourlyLimit is not 0 and (< 10 or > 1_000_000))
            throw new InvalidOperationException($"{SectionName}:HourlyLimit must be between 10 and 1000000, or 0 when it is not known.");

        if (TimeoutSeconds is < 1 or > 60)
            throw new InvalidOperationException($"{SectionName}:TimeoutSeconds must be between 1 and 60.");
    }
}
