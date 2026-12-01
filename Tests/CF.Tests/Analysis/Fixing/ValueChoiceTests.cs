using CF.Analysis.Fixing;
using CF.Core.Code;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Which value a writer is asked to write: the values it reaches that the rule's own test accepts, then one.
/// </summary>
public sealed class ValueChoiceTests
{
    private static FixDecision DecideFor(RuleCondition requirement, StubWriter writer, PropertyValue current)
    {
        var rule = Requiring("widget", NoConditions, Conditions(requirement));
        var artifact = ArtifactOf("widget", Prop(writer.Property, current));

        return Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));
    }

    private static StubWriter ReachingNumbers(string property, params long[] numbers)
    {
        var writer = new StubWriter("widget", property);

        foreach(var number in numbers)
        {
            writer.Keeping(Number(number));
        }

        return writer;
    }

    /// <summary>
    /// A condition that is at most keeps the values at or below its bound.
    /// </summary>
    [Fact]
    public void AtMostKeepsTheValuesAtOrBelowTheBound()
    {
        var writer = ReachingNumbers("variables", 3, 4, 2);

        var decision = DecideFor(Condition("variables", Comparison.AtMost, Number(2)), writer, Number(9));

        Assert.Equal(Number(2), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A condition that is at least keeps the values at or above its bound.
    /// </summary>
    [Fact]
    public void AtLeastKeepsTheValuesAtOrAboveTheBound()
    {
        var writer = ReachingNumbers("variables", 1, 2, 3);

        var decision = DecideFor(Condition("variables", Comparison.AtLeast, Number(3)), writer, Number(0));

        Assert.Equal(Number(3), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A condition that is keeps only the value it names.
    /// </summary>
    [Fact]
    public void IsKeepsOnlyTheNamedValue()
    {
        var writer = ReachingNumbers("variables", 1, 2, 3);

        var decision = DecideFor(Condition("variables", Comparison.Is, Number(2)), writer, Number(0));

        Assert.Equal(Number(2), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A condition that is one of keeps the values on its list.
    /// </summary>
    [Fact]
    public void IsOneOfKeepsTheValuesOnTheList()
    {
        var writer = ReachingNumbers("variables", 1, 2, 3, 4);

        var decision = DecideFor(Condition("variables", Comparison.IsOneOf, Number(3), Number(4)), writer, Number(0));

        Assert.Equal(Number(3), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A condition that is not with a list drops every value on the list.
    /// </summary>
    [Fact]
    public void IsNotWithAListDropsEveryValueOnTheList()
    {
        var writer = ReachingNumbers("variables", 1, 2, 3);

        var decision = DecideFor(Condition("variables", Comparison.IsNot, Number(1), Number(2)), writer, Number(1));

        Assert.Equal(Number(3), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A condition that matches keeps the values the pattern matches, with ? for one character.
    /// </summary>
    [Fact]
    public void MatchesKeepsTheValuesTheWildcardMatches()
    {
        var writer = new StubWriter("widget", "label").Keeping(Text("Alpha")).Keeping(Text("Bata")).Keeping(Text("Beta"));

        var decision = DecideFor(Condition("label", Comparison.Matches, Text("B?ta")), writer, Text("Zeta"));

        Assert.Equal(Text("Bata"), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// At most 2 is met by a writer that reaches 1.
    /// </summary>
    [Fact]
    public void AtMostTwoIsMetByAWriterThatReachesOne()
    {
        var writer = ReachingNumbers("variables", 1);

        var decision = DecideFor(Condition("variables", Comparison.AtMost, Number(2)), writer, Number(5));

        Assert.True(decision.IsFix);
        Assert.Equal(Number(1), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// Is 2 is not met by a writer that reaches 1, and the sentence says so.
    /// </summary>
    [Fact]
    public void IsTwoIsNotMetByAWriterThatReachesOne()
    {
        var writer = ReachingNumbers("variables", 1);

        var decision = DecideFor(Condition("variables", Comparison.Is, Number(2)), writer, Number(5));

        Assert.False(decision.IsFix);
        Assert.Equal("`variables` can only become 1, and the rule asks variables is 2", decision.Reason);
    }

    /// <summary>
    /// Two equal values count as one: a single value that changes the program is still taken.
    /// </summary>
    [Fact]
    public void EqualValuesCountOnce()
    {
        var writer = new StubWriter("widget", "variables").Changing(Number(2)).Changing(Number(2));

        var decision = DecideFor(Condition("variables", Comparison.AtLeast, Number(2)), writer, Number(0));

        Assert.True(decision.IsFix);
        Assert.Equal(Number(2), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// A value that keeps the program wins over one that changes it, whatever their order.
    /// </summary>
    [Fact]
    public void AValueThatKeepsTheProgramWinsWhateverTheOrder()
    {
        var changingFirst = new StubWriter("widget", "variables").Changing(Number(1)).Keeping(Number(2));
        var keepingFirst = new StubWriter("widget", "variables").Keeping(Number(2)).Changing(Number(1));
        var requirement = Condition("variables", Comparison.AtLeast, Number(1));

        var first = DecideFor(requirement, changingFirst, Number(0));
        var second = DecideFor(requirement, keepingFirst, Number(0));

        Assert.Equal(Number(2), first.Steps[0].Value.Value);
        Assert.Equal(Number(2), second.Steps[0].Value.Value);
    }

    /// <summary>
    /// When no value keeps the program, the one value that changes it is taken and marked as changing.
    /// </summary>
    [Fact]
    public void ExactlyOneChangingValueIsTaken()
    {
        var writer = new StubWriter("widget", "variables").Changing(Number(1)).Changing(Number(7));

        var decision = DecideFor(Condition("variables", Comparison.AtLeast, Number(5)), writer, Number(0));

        Assert.True(decision.IsFix);
        Assert.Equal(Number(7), decision.Steps[0].Value.Value);
        Assert.False(decision.Steps[0].Value.KeepsProgram);
    }

    /// <summary>
    /// When two values change the program and none keeps it, there is no fix and both are named.
    /// </summary>
    [Fact]
    public void TwoChangingValuesAreRefusedWithBothNamed()
    {
        var writer = new StubWriter("widget", "writtenAccess").Changing(Text("public")).Changing(Text("private"));
        var requirement = Condition("writtenAccess", Comparison.IsNot, Text("internal"));

        var decision = DecideFor(requirement, writer, Text("internal"));

        Assert.False(decision.IsFix);
        Assert.Equal("`writtenAccess` can become `public` or `private`, and the rule does not say which", decision.Reason);
    }

    /// <summary>
    /// An open word is given the values the rule names, and the writer says which of them it can reach.
    /// </summary>
    [Fact]
    public void AnOpenWordIsGivenTheValuesTheRuleNames()
    {
        var writer = new StubWriter("widget", "name") { IsOpenWord = true }.Keeping(Text("Beta")).Keeping(Text("Gamma"));
        var requirement = Condition("name", Comparison.IsOneOf, Text("Alpha"), Text("Beta"), Text("Alpha"));

        var decision = DecideFor(requirement, writer, Text("Delta"));

        Assert.True(decision.IsFix);
        Assert.Equal(Text("Beta"), decision.Steps[0].Value.Value);
        Assert.Equal(2, writer.Named.Count);
        Assert.Equal(Text("Alpha"), writer.Named[0]);
        Assert.Equal(Text("Beta"), writer.Named[1]);
    }

    /// <summary>
    /// An open word with only a pattern in the rule has no value to write: the rule does not name one.
    /// </summary>
    [Fact]
    public void AnOpenWordWithOnlyAPatternNamesNoValue()
    {
        var writer = new StubWriter("widget", "name") { IsOpenWord = true }.Keeping(Text("IShape"));

        var decision = DecideFor(Condition("name", Comparison.Matches, Text("I*")), writer, Text("Shape"));

        Assert.False(decision.IsFix);
        Assert.Equal("the rule does not name a value for `name`", decision.Reason);
    }
}