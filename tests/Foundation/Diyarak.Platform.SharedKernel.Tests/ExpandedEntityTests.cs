namespace Diyarak.Platform.SharedKernel.Tests;

public sealed class ExpandedEntityTests
{
    private sealed class TestEntity(Guid id) : Entity<Guid>(id);
    private sealed class OtherEntity(Guid id) : Entity<Guid>(id);

    [Fact]
    public void Equality_operator_same_id()
    {
        Guid id = Guid.NewGuid();
        TestEntity a = new(id);
        TestEntity b = new(id);

        Assert.True(a == b);
        Assert.False(a != b);
    }

    [Fact]
    public void Inequality_operator_different_id()
    {
        TestEntity a = new(Guid.NewGuid());
        TestEntity b = new(Guid.NewGuid());

        Assert.True(a != b);
        Assert.False(a == b);
    }

    [Fact]
    public void Null_equality()
    {
        TestEntity a = new(Guid.NewGuid());

        Assert.False(a == null);
        Assert.True(a != null);
        Assert.True((TestEntity?)null == null);
    }

    [Fact]
    public void GetHashCode_same_for_equal_entities()
    {
        Guid id = Guid.NewGuid();
        Assert.Equal(new TestEntity(id).GetHashCode(), new TestEntity(id).GetHashCode());
    }

    [Fact]
    public void GetHashCode_differs_for_different_types()
    {
        Guid id = Guid.NewGuid();
        Assert.NotEqual(new TestEntity(id).GetHashCode(), new OtherEntity(id).GetHashCode());
    }

    [Fact]
    public void Equals_object_returns_false_for_non_entity()
    {
        TestEntity entity = new(Guid.NewGuid());
        Assert.False(entity.Equals("not an entity"));
    }

    [Fact]
    public void Equals_null_returns_false()
    {
        TestEntity entity = new(Guid.NewGuid());
        Assert.False(entity.Equals((Entity<Guid>?)null));
    }
}
