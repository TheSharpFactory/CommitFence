using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Rules;

/// <summary>
/// What an artifact needs made true for a rule, found with the same evaluation the review uses.
/// </summary>
public sealed class ArtifactNeedTests
{
    /// <summary>
    /// A rule that requires gives every require condition that fails, not only the first.
    /// </summary>
    [Fact]
    public void ARequiringRuleGivesEveryRequireConditionThatFails()
    {
        var first = Condition("alpha", Comparison.Is, Number(1));
        var second = Condition("beta", Comparison.Is, Number(2));
        var third = Condition("gamma", Comparison.Is, Number(3));
        var rule = Requiring("widget", NoConditions, Conditions(first, second, third));
        var artifact = ArtifactOf("widget", Prop("alpha", Number(9)), Prop("beta", Number(2)), Prop("gamma", Number(8)));

        var need = RuleTrial.FindNeed(rule, artifact);

        Assert.False(need.Forbids);
        Assert.Equal(2, need.Conditions.Count);
        Assert.Same(first, need.Conditions[0]);
        Assert.Same(third, need.Conditions[1]);
    }

    /// <summary>
    /// A rule that forbids gives its where conditions, which all hold.
    /// </summary>
    [Fact]
    public void AForbiddingRuleGivesItsWhereConditions()
    {
        var first = Condition("alpha", Comparison.Is, Number(1));
        var second = Condition("beta", Comparison.AtLeast, Number(2));
        var rule = Forbidding("widget", Conditions(first, second));
        var artifact = ArtifactOf("widget", Prop("alpha", Number(1)), Prop("beta", Number(5)));

        var need = RuleTrial.FindNeed(rule, artifact);

        Assert.True(need.Forbids);
        Assert.Equal(2, need.Conditions.Count);
        Assert.Same(first, need.Conditions[0]);
        Assert.Same(second, need.Conditions[1]);
    }

    /// <summary>
    /// An artifact that follows the rule needs nothing.
    /// </summary>
    [Fact]
    public void AnArtifactThatFollowsTheRuleNeedsNothing()
    {
        var rule = Requiring("widget", NoConditions, Conditions(Condition("alpha", Comparison.Is, Number(1))));
        var artifact = ArtifactOf("widget", Prop("alpha", Number(1)));

        var need = RuleTrial.FindNeed(rule, artifact);

        Assert.Null(need);
    }

    /// <summary>
    /// An artifact a where condition leaves out needs nothing, whether the rule requires or forbids.
    /// </summary>
    [Fact]
    public void AnArtifactAWhereLeavesOutNeedsNothing()
    {
        var where = Conditions(Condition("beta", Comparison.Is, Number(7)));
        var requiring = Requiring("widget", where, Conditions(Condition("alpha", Comparison.Is, Number(1))));
        var forbidding = Forbidding("widget", where);
        var artifact = ArtifactOf("widget", Prop("alpha", Number(9)), Prop("beta", Number(6)));

        Assert.Null(RuleTrial.FindNeed(requiring, artifact));
        Assert.Null(RuleTrial.FindNeed(forbidding, artifact));
    }
}