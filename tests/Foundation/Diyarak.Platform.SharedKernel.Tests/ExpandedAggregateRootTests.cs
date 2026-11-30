namespace Diyarak.Platform.SharedKernel.Tests;

public sealed class ExpandedAggregateRootTests
{
    private sealed record TestEvent(string Name) : DomainEvent;
    private sealed class TestAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Raise(string name) => RaiseDomainEvent(new TestEvent(name));
    }

    [Fact]
    public void Multiple_events_are_collected_in_order()
    {
        TestAggregate agg = new(Guid.NewGuid());
        agg.Raise("first");
        agg.Raise("second");
        agg.Raise("third");

        Assert.Equal(3, agg.DomainEvents.Count);
        Assert.Equal("first", ((TestEvent)agg.DomainEvents.First()).Name);
    }

    [Fact]
    public void ClearDomainEvents_empties_collection()
    {
        TestAggregate agg = new(Guid.NewGuid());
        agg.Raise("event");
        agg.ClearDomainEvents();

        Assert.Empty(agg.DomainEvents);
    }

    [Fact]
    public void Null_event_throws()
    {
        TestAggregate agg = new(Guid.NewGuid());

        var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
        {
            typeof(AggregateRoot<Guid>)
                .GetMethod("RaiseDomainEvent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(agg, [null]);
        });
        Assert.IsType<ArgumentNullException>(ex.InnerException);
    }

    [Fact]
    public void DomainEvent_has_unique_id()
    {
        TestEvent a = new("a");
        TestEvent b = new("b");

        Assert.NotEqual(a.EventId, b.EventId);
    }

    [Fact]
    public void DomainEvent_has_occurred_time()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        TestEvent e = new("test");
        DateTimeOffset after = DateTimeOffset.UtcNow;

        Assert.InRange(e.OccurredOnUtc, before, after);
    }

    [Fact]
    public void DomainEvent_custom_time()
    {
        DateTimeOffset custom = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        CustomTimeEvent e = new(custom);

        Assert.Equal(custom, e.OccurredOnUtc);
    }

    [Fact]
    public void Aggregate_inherits_entity_equality()
    {
        Guid id = Guid.NewGuid();
        TestAggregate a = new(id);
        TestAggregate b = new(id);

        Assert.Equal(a, b);
    }

    private sealed record CustomTimeEvent : DomainEvent
    {
        public CustomTimeEvent(DateTimeOffset time) : base(time) { }
    }
}
