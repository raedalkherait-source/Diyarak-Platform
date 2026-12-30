namespace Diyarak.Platform.Messaging.Smtp;

/// <param name="Subject">What the mailbox lists, without the name of the platform: the sender's name has it.</param>
/// <param name="Text">One or more paragraphs, each on a line of its own.</param>
/// <param name="Link">The page that the message is about.</param>
/// <param name="Code">A one-time code, shown large.</param>
/// <param name="Stop">For messages that somebody may not want any more (ADR-0291).</param>
public sealed record EmailMessage(string Subject, string Text, Uri? Link = null, string? Code = null, EmailStop? Stop = null)
{
    /// <summary>For readers without HTML, and for the log in Development.</summary>
    public string PlainText =>
        string.Join("\n\n", new[]
        {
            Code,
            Text.Replace("\n", "\n\n", StringComparison.Ordinal),
            Link?.AbsoluteUri,
            Stop is null ? null : $"{EmailStop.Label}: {Stop.Page.AbsoluteUri}",
        }.Where(part => !string.IsNullOrEmpty(part)));
}

/// <param name="Page">Asks once more, because mailboxes open the links of a message to look for harm.</param>
/// <param name="OneClick">Where the mailbox's own button for unsubscribing sends its request (RFC 8058).</param>
public sealed record EmailStop(Uri Page, Uri OneClick)
{
    public const string Label = "إيقاف هذه الرسائل";
}
