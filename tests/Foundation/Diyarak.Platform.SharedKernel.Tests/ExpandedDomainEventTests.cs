namespace Diyarak.Platform.SharedKernel.Tests;

public sealed record TestEvent : DomainEvent
{
    public TestEvent(DateTimeOffset? occurredOnUtc = null) : base(occurredOnUtc) { }
    public string Payload { get; init; } = "test";
}

public sealed class ExpandedDomainEventTests
{
    [Fact]
    public void Default_constructor_generates_event_id()
    {
        var e = new TestEvent();
        Assert.NotEqual(Guid.Empty, e.EventId);
    }

    [Fact]
    public void Default_constructor_sets_occurred_on_utc()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        var e = new TestEvent();
        DateTimeOffset after = DateTimeOffset.UtcNow;
        Assert.InRange(e.OccurredOnUtc, before, after);
    }

    [Fact]
    public void Explicit_occurred_on_is_preserved()
    {
        var ts = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var e = new TestEvent(ts);
        Assert.Equal(ts, e.OccurredOnUtc);
    }

    [Fact]
    public void Two_events_have_distinct_ids()
    {
        var a = new TestEvent();
        var b = new TestEvent();
        Assert.NotEqual(a.EventId, b.EventId);
    }

    [Fact]
    public void Record_equality_uses_event_id()
    {
        var a = new TestEvent();
        var b = new TestEvent();
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void With_expression_preserves_event_id()
    {
        var original = new TestEvent();
        var copy = original with { Payload = "changed" };
        Assert.Equal(original.EventId, copy.EventId);
        Assert.Equal("changed", copy.Payload);
    }

    [Fact]
    public void Null_occurred_on_defaults_to_utc_now()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        var e = new TestEvent(null);
        Assert.True(e.OccurredOnUtc >= before);
    }
}
