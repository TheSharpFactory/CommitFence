using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// What is decided for an artifact that breaks a rule that requires.
/// </summary>
public sealed class RequiringDecisionTests
{
    /// <summary>
    /// The first value the writer reaches that passes the rule is chosen.
    /// </summary>
    [Fact]
    public void AValueThatPassesTheRuleIsChosen()
    {
        var writer = new StubWriter("widget", "size").Keeping(Number(5)).Keeping(Number(3)).Keeping(Number(1));
        var rule = Requiring("widget", NoConditions, Conditions(Condition("size", Comparison.AtMost, Number(3))));
        var artifact = ArtifactOf("widget", Prop("size", Number(8)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Single(decision.Steps);
        Assert.Same(writer, decision.Steps[0].Writer);
        Assert.Equal(Number(3), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A value that would pass the require condition but break a where condition on the same property is never chosen.
    /// </summary>
    [Fact]
    public void AValueThatBreaksAWhereOnTheSamePropertyIsNeverChosen()
    {
        var writer = new StubWriter("widget", "size").Keeping(Number(9)).Keeping(Number(3));
        var where = Conditions(Condition("size", Comparison.AtMost, Number(4)));
        var rule = Requiring("widget", where, Conditions(Condition("size", Comparison.AtLeast, Number(3))));
        var artifact = ArtifactOf("widget", Prop("size", Number(2)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Equal(Number(3), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// When the only value the writer reaches breaks a where condition, there is no fix and the sentence says why.
    /// </summary>
    [Fact]
    public void ANoFixIsGivenWhenTheOnlyValueBreaksAWhere()
    {
        var writer = new StubWriter("widget", "size").Keeping(Number(9));
        var where = Conditions(Condition("size", Comparison.AtMost, Number(4)));
        var rule = Requiring("widget", where, Conditions(Condition("size", Comparison.AtLeast, Number(3))));
        var artifact = ArtifactOf("widget", Prop("size", Number(2)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("`size` can only become 9, and the rule asks size is at most 4", decision.Reason);
    }

    /// <summary>
    /// A failed requirement whose property has no writer names its word.
    /// </summary>
    [Fact]
    public void ARequirementWithNoWriterNamesItsWord()
    {
        var rule = Requiring("widget", NoConditions, Conditions(Condition("parameterCount", Comparison.AtMost, Number(3))));
        var artifact = ArtifactOf("widget", Prop("parameterCount", Number(5)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("`parameterCount` cannot be changed automatically", decision.Reason);
    }

    /// <summary>
    /// Every failed requirement gets a step, in the order the rule wrote them.
    /// </summary>
    [Fact]
    public void EveryFailedRequirementGetsAStepInTheOrderTheRuleWroteThem()
    {
        var alphaWriter = new StubWriter("widget", "alpha").Keeping(Number(1));
        var betaWriter = new StubWriter("widget", "beta").Keeping(Number(2));
        var require = Conditions(Condition("beta", Comparison.Is, Number(2)), Condition("alpha", Comparison.Is, Number(1)));
        var rule = Requiring("widget", NoConditions, require);
        var artifact = ArtifactOf("widget", Prop("alpha", Number(0)), Prop("beta", Number(0)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(alphaWriter, betaWriter), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Equal(2, decision.Steps.Count);
        Assert.Same(betaWriter, decision.Steps[0].Writer);
        Assert.Same(alphaWriter, decision.Steps[1].Writer);
    }

    /// <summary>
    /// One requirement that cannot be written refuses the whole place, even when another one can.
    /// </summary>
    [Fact]
    public void OneRequirementThatCannotBeWrittenRefusesTheWholePlace()
    {
        var alphaWriter = new StubWriter("widget", "alpha").Keeping(Number(1));
        var require = Conditions(Condition("alpha", Comparison.Is, Number(1)), Condition("beta", Comparison.Is, Number(2)));
        var rule = Requiring("widget", NoConditions, require);
        var artifact = ArtifactOf("widget", Prop("alpha", Number(0)), Prop("beta", Number(0)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(alphaWriter), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("`beta` cannot be changed automatically", decision.Reason);
    }

    /// <summary>
    /// Two failed conditions on one property are served by one step, with a value that passes both.
    /// </summary>
    [Fact]
    public void TwoConditionsOnOnePropertyAreServedByOneStep()
    {
        var writer = new StubWriter("widget", "size").Keeping(Number(1)).Keeping(Number(2)).Keeping(Number(4));
        var require = Conditions(Condition("size", Comparison.AtLeast, Number(3)), Condition("size", Comparison.IsNot, Number(1)));
        var rule = Requiring("widget", NoConditions, require);
        var artifact = ArtifactOf("widget", Prop("size", Number(1)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Single(decision.Steps);
        Assert.Equal(Number(4), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// The writer's own reason for a place is the reason of the decision.
    /// </summary>
    [Fact]
    public void TheWritersOwnReasonIsTheReasonOfTheDecision()
    {
        var writer = new StubWriter("widget", "label") { Reason = "the label is written in a place the fix cannot reach" };
        var rule = Requiring("widget", NoConditions, Conditions(Condition("label", Comparison.Is, Text("x"))));
        var artifact = ArtifactOf("widget", Prop("label", Text("y")));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("the label is written in a place the fix cannot reach", decision.Reason);
    }
}