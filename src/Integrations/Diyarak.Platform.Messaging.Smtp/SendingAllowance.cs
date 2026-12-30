namespace Diyarak.Platform.Messaging.Smtp;

/// <summary>
/// How much of what the mailbox may send in an hour and in a day is used (ADR-0293, ADR-0295). Sign-in codes always go out. What can wait stops earlier, so
/// that it does not take the place of the codes. The count is kept in memory and starts anew with the server.
/// </summary>
public sealed class SendingAllowance
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromHours(24);

    private readonly Queue<DateTimeOffset> _sent = new();
    private readonly Lock _lock = new();
    private readonly TimeProvider _timeProvider;

    /// <param name="dailyLimit">What the provider allows in 24 hours, or 0 when nobody knows.</param>
    /// <param name="hourlyLimit">What the provider allows in an hour, or 0 when nobody knows.</param>
    /// <param name="timeProvider">The clock.</param>
    public SendingAllowance(int dailyLimit, int hourlyLimit, TimeProvider timeProvider)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dailyLimit);
        ArgumentOutOfRangeException.ThrowIfNegative(hourlyLimit);
        ArgumentNullException.ThrowIfNull(timeProvider);
        DailyLimit = dailyLimit;
        HourlyLimit = hourlyLimit;
        _timeProvider = timeProvider;
    }

    public int DailyLimit { get; }

    public int HourlyLimit { get; }

    /// <summary>Messages of the last 24 hours. Not counted without a limit.</summary>
    public int Sent
    {
        get
        {
            lock (_lock)
            {
                Forget();
                return _sent.Count;
            }
        }
    }

    /// <summary>Messages of the last hour. Not counted without a limit.</summary>
    public int SentLastHour
    {
        get
        {
            lock (_lock)
            {
                DateTimeOffset oldest = _timeProvider.GetUtcNow() - Hour;
                return _sent.Count(sentAt => sentAt > oldest);
            }
        }
    }

    /// <summary>Alerts for saved searches: up to half of each limit.</summary>
    public int RoomForAlerts => RoomUpTo(50);

    /// <summary>Notices to owners: up to seven tenths. The rest is for codes.</summary>
    public int RoomForNotices => RoomUpTo(70);

    /// <summary>Counts a message that the server took.</summary>
    public void Record()
    {
        if (DailyLimit == 0 && HourlyLimit == 0)
            return;

        lock (_lock)
        {
            Forget();
            _sent.Enqueue(_timeProvider.GetUtcNow());
        }
    }

    private int RoomUpTo(int percent) =>
        Math.Min(Room(DailyLimit, percent, Sent), Room(HourlyLimit, percent, SentLastHour));

    private static int Room(int limit, int percent, int sent) =>
        limit == 0 ? int.MaxValue : Math.Max(0, (int)((long)limit * percent / 100) - sent);

    private void Forget()
    {
        DateTimeOffset oldest = _timeProvider.GetUtcNow() - Day;
        while (_sent.TryPeek(out DateTimeOffset sentAt) && sentAt <= oldest)
            _sent.Dequeue();
    }
}
