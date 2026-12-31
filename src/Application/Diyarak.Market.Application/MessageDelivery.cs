namespace Diyarak.Market.Application;

/// <summary>What became of a message to a user.</summary>
public enum MessageDelivery
{
    Sent = 1,

    /// <summary>The user has no address, or one that does not exist.</summary>
    Unreachable = 2,

    /// <summary>It certainly did not go out, for a reason that may pass, such as a mail server that refuses for now (ADR-0297).</summary>
    Deferred = 3,
}

/// <summary>Shared by the runs that send messages.</summary>
internal static class MessageRuns
{
    /// <summary>After so many the mail server is at fault. One alone may be about the address.</summary>
    internal const int MaximumDeferred = 3;
}
