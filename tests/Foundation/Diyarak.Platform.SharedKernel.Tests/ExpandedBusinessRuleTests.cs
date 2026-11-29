namespace Diyarak.Platform.SharedKernel.Tests;

public sealed class ExpandedBusinessRuleTests
{
    private sealed class ValidRule : IBusinessRule
    {
        public string Message => "Should not break";
        public bool IsBroken() => false;
    }

    private sealed class BrokenRule : IBusinessRule
    {
        public string Message => "Rule is broken";
        public bool IsBroken() => true;
    }

    [Fact]
    public void Check_passes_for_valid_rule()
    {
        BusinessRule.Check(new ValidRule());
    }

    [Fact]
    public void Check_throws_for_broken_rule()
    {
        var ex = Assert.Throws<BusinessRuleValidationException>(
            () => BusinessRule.Check(new BrokenRule()));
        Assert.Equal("Rule is broken", ex.Message);
    }

    [Fact]
    public void Exception_exposes_rule()
    {
        var rule = new BrokenRule();
        var ex = Assert.Throws<BusinessRuleValidationException>(
            () => BusinessRule.Check(rule));
        Assert.Same(rule, ex.Rule);
    }

    [Fact]
    public void Check_rejects_null_rule()
    {
        Assert.Throws<ArgumentNullException>(() => BusinessRule.Check(null!));
    }

    [Fact]
    public void Exception_rejects_null_rule()
    {
        Assert.Throws<ArgumentNullException>(() => new BusinessRuleValidationException(null!));
    }
}
