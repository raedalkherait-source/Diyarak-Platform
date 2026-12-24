using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Messaging.Http;

namespace Diyarak.Api.Messaging;

/// <summary>One SMS provider: its configuration section and settings.</summary>
internal sealed record SmsProvider(string Section, HttpSmsGatewayOptions Options)
{
    /// <summary>The named HTTP client the provider sends through.</summary>
    internal string ClientName => $"sms:{Section}";
}

/// <summary>
/// Sends one-time codes, alerts and notices through the configured SMS providers: the primary
/// first, then the fallback when it fails (ADR-0106). A provider that failed goes to the back of
/// the line for <see cref="RestPeriod"/>, so a provider that is down costs one failed attempt, not
/// one per message, and is tried first again once the period ends.
/// </summary>
internal sealed partial class SmsGateway : IOtpSender
{
    internal static readonly TimeSpan RestPeriod = TimeSpan.FromMinutes(5);

    private readonly Slot[] _slots;
    private readonly IHttpClientFactory _clients;
    private readonly TimeProvider _time;
    private readonly ILogger<SmsGateway> _logger;

    public SmsGateway(
        IReadOnlyList<SmsProvider> providers,
        IHttpClientFactory clients,
        TimeProvider time,
        ILogger<SmsGateway> logger)
    {
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);

        if (providers.Count == 0)
            throw new ArgumentException("At least one SMS provider is required.", nameof(providers));

        _slots = [.. providers.Select(provider => new Slot(provider))];
        _clients = clients;
        _time = time;
        _logger = logger;
    }

    /// <summary>The providers' sections, primary first.</summary>
    internal IReadOnlyList<string> Sections => [.. _slots.Select(slot => slot.Provider.Section)];

    /// <summary>Whether some provider can deliver arbitrary text (its parameters use <c>{message}</c>).</summary>
    public bool SupportsText => _slots.Any(slot => slot.Provider.Options.SupportsText);

    public Task SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        return SendThroughAsync(_slots, (sender, token) => sender.SendAsync(phoneNumber, code, token), cancellationToken);
    }

    /// <summary>
    /// Sends a free-text message (an alert or notice) through the providers that take
    /// <c>{message}</c>. Requires <see cref="SupportsText"/>.
    /// </summary>
    public Task SendTextAsync(PhoneNumber phoneNumber, string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        Slot[] slots = [.. _slots.Where(slot => slot.Provider.Options.SupportsText)];
        if (slots.Length == 0)
            throw new InvalidOperationException("No SMS provider's parameters include {message}.");

        return SendThroughAsync(slots, (sender, token) => sender.SendTextAsync(phoneNumber, text, token), cancellationToken);
    }

    private async Task SendThroughAsync(
        Slot[] slots,
        Func<HttpSmsGatewayOtpSender, CancellationToken, Task> send,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = _time.GetUtcNow();
        // Providers that failed recently go last, each group in the configured order.
        Slot[] order = [.. slots.Where(slot => !slot.IsResting(now)), .. slots.Where(slot => slot.IsResting(now))];
        var failures = new List<string>(order.Length);

        for (int index = 0; index < order.Length; index++)
        {
            Slot slot = order[index];
            var sender = new HttpSmsGatewayOtpSender(_clients.CreateClient(slot.Provider.ClientName), slot.Provider.Options);

            try
            {
                await send(sender, cancellationToken);
            }
            catch (OtpDeliveryException exception)
            {
                // Delivery exceptions never carry the code, the number or a credential.
                slot.Rest(_time.GetUtcNow() + RestPeriod);
                failures.Add($"{slot.Provider.Section}: {exception.Message}");

                if (index + 1 < order.Length)
                {
                    LogFailover(_logger, exception, slot.Provider.Section, order[index + 1].Provider.Section);
                    continue;
                }

                LogFailed(_logger, exception, slot.Provider.Section);
                if (order.Length == 1)
                    throw;

                throw new OtpDeliveryException($"No SMS provider delivered the message. {string.Join(" ", failures)}", exception);
            }

            if (slot.Recover())
                LogRecovered(_logger, slot.Provider.Section);

            return;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMS provider {Failed} failed; trying {Next}.")]
    private static partial void LogFailover(ILogger logger, Exception exception, string failed, string next);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SMS provider {Failed} failed and no other provider is left.")]
    private static partial void LogFailed(ILogger logger, Exception exception, string failed);

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS provider {Section} is delivering again.")]
    private static partial void LogRecovered(ILogger logger, string section);

    private sealed class Slot(SmsProvider provider)
    {
        private long _restUntilTicks;

        public SmsProvider Provider { get; } = provider;

        public bool IsResting(DateTimeOffset now) => now.UtcTicks < Interlocked.Read(ref _restUntilTicks);

        public void Rest(DateTimeOffset until) => Interlocked.Exchange(ref _restUntilTicks, until.UtcTicks);

        /// <summary>Clears a past failure; true when there was one.</summary>
        public bool Recover() => Interlocked.Exchange(ref _restUntilTicks, 0) != 0;
    }
}
