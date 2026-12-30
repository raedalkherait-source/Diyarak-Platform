namespace Diyarak.Platform.Messaging.Smtp;

/// <param name="Subject">What the mailbox lists, without the name of the platform: the sender's name has it.</param>
/// <param name="Text">One or more paragraphs, each on a line of its own.</param>
/// <param name="Link">The page that the message is about.</param>
/// <param name="Code">A one-time code, shown large.</param>
public sealed record EmailMessage(string Subject, string Text, Uri? Link = null, string? Code = null)
{
    /// <summary>For readers without HTML, and for the log in Development.</summary>
    public string PlainText =>
        string.Join("\n\n", new[] { Code, Text.Replace("\n", "\n\n", StringComparison.Ordinal), Link?.AbsoluteUri }.Where(part => !string.IsNullOrEmpty(part)));
}
