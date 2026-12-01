using CF.Analysis.Fixing;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The reason of a value no fix can give: with up to three values they are named, with more the reason says none meets the rule.
/// </summary>
public sealed class ManyValuesReasonTests
{
    private static FixDecision DecideFor(params long[] numbers)
    {
        var writer = new StubWriter("widget", "size");

        foreach(var number in numbers)
        {
            writer.Changing(Number(number));
        }

        var rule = Requiring("widget", NoConditions, Conditions(Condition("size", Comparison.Is, Number(99))));
        var artifact = ArtifactOf("widget", Prop("size", Number(5)));

        return Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));
    }

    /// <summary>
    /// Three values are named one by one in the reason.
    /// </summary>
    [Fact]
    public void ThreeValuesThatDoNotMeetTheRuleAreNamed()
    {
        var decision = DecideFor(1, 2, 3);

        Assert.False(decision.IsFix);
        Assert.Equal("`size` can only become 1, 2 or 3; the rule asks: size is 99", decision.Reason);
    }

    /// <summary>
    /// Four values are not listed: the reason says that no value meets the rule and what the rule asks.
    /// </summary>
    [Fact]
    public void FourValuesThatDoNotMeetTheRuleAreNotListed()
    {
        var decision = DecideFor(1, 2, 3, 4);

        Assert.False(decision.IsFix);
        Assert.Equal("no value a fix can give `size` here meets the rule; the rule asks: size is 99", decision.Reason);
    }
}