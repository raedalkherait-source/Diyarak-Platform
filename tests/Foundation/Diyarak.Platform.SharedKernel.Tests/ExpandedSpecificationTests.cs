namespace Diyarak.Platform.SharedKernel.Tests;

public sealed class ExpandedSpecificationTests
{
    private sealed class GreaterThan(int threshold) : Specification<int>
    {
        public override bool IsSatisfiedBy(int candidate) => candidate > threshold;
    }

    private sealed class LessThan(int threshold) : Specification<int>
    {
        public override bool IsSatisfiedBy(int candidate) => candidate < threshold;
    }

    [Fact]
    public void And_both_must_pass()
    {
        Specification<int> spec = new GreaterThan(0).And(new LessThan(10));

        Assert.True(spec.IsSatisfiedBy(5));
        Assert.False(spec.IsSatisfiedBy(10));
        Assert.False(spec.IsSatisfiedBy(0));
    }

    [Fact]
    public void Or_either_passes()
    {
        Specification<int> spec = new GreaterThan(10).Or(new LessThan(0));

        Assert.True(spec.IsSatisfiedBy(15));
        Assert.True(spec.IsSatisfiedBy(-1));
        Assert.False(spec.IsSatisfiedBy(5));
    }

    [Fact]
    public void Not_inverts_result()
    {
        Specification<int> spec = new GreaterThan(5).Not();

        Assert.True(spec.IsSatisfiedBy(3));
        Assert.False(spec.IsSatisfiedBy(10));
    }

    [Fact]
    public void Triple_chain_And_Or_Not()
    {
        Specification<int> spec = new GreaterThan(0)
            .And(new LessThan(100))
            .Or(new GreaterThan(200).Not());

        Assert.True(spec.IsSatisfiedBy(50));
        Assert.True(spec.IsSatisfiedBy(-5));
        Assert.False(spec.IsSatisfiedBy(201));
    }

    [Fact]
    public void Not_of_And()
    {
        Specification<int> spec = new GreaterThan(0).And(new LessThan(10)).Not();

        Assert.False(spec.IsSatisfiedBy(5));
        Assert.True(spec.IsSatisfiedBy(15));
    }
}
