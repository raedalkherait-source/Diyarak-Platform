namespace Diyarak.Platform.SharedKernel.Tests;

public sealed class ValueObjectTests
{
    private sealed class Address : ValueObject
    {
        public string City { get; }
        public string Street { get; }
        public Address(string city, string street) { City = city; Street = street; }
        protected override IEnumerable<object?> GetEqualityComponents() { yield return City; yield return Street; }
    }

    private sealed class OtherValue : ValueObject
    {
        public string Name { get; }
        public OtherValue(string name) => Name = name;
        protected override IEnumerable<object?> GetEqualityComponents() { yield return Name; }
    }

    [Fact]
    public void Equal_components_are_equal()
    {
        Address a = new("Damascus", "Main");
        Address b = new("Damascus", "Main");

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Different_components_are_not_equal()
    {
        Address a = new("Damascus", "Main");
        Address b = new("Damascus", "Side");

        Assert.False(a.Equals(b));
    }

    [Fact]
    public void Different_types_are_not_equal()
    {
        Address address = new("Damascus", "Main");
        OtherValue other = new("Damascus");

        Assert.False(address.Equals(other));
    }

    [Fact]
    public void Null_is_not_equal()
    {
        Address address = new("Damascus", "Main");
        Assert.False(address.Equals((ValueObject?)null));
    }

    [Fact]
    public void Equals_object_overload()
    {
        Address a = new("Damascus", "Main");
        Address b = new("Damascus", "Main");

        Assert.True(a.Equals((object)b));
        Assert.False(a.Equals((object?)null));
        Assert.False(a.Equals("not a value object"));
    }
}
