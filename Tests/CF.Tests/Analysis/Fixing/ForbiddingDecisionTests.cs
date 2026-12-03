using CF.Analysis.Catalog.Types;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// What is decided for an artifact that breaks a rule that forbids: it must leave one way only.
/// </summary>
public sealed class ForbiddingDecisionTests
{
    /// <summary>
    /// The one condition that can change is taken, with a value its where refuses.
    /// </summary>
    [Fact]
    public void TheOneChangeableConditionIsTaken()
    {
        var writer = new StubWriter("widget", "counter").Keeping(Number(3)).Keeping(Number(1));
        var where = Conditions(Condition("counter", Comparison.Is, Number(3)), Condition("parameterCount", Comparison.AtLeast, Number(2)));
        var rule = Forbidding("widget", where);
        var artifact = ArtifactOf("widget", Prop("counter", Number(3)), Prop("parameterCount", Number(4)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Single(decision.Steps);
        Assert.Same(writer, decision.Steps[0].Writer);
        Assert.Equal(Number(1), decision.Steps[0].Value.Value);
    }

    /// <summary>
    /// Two ways are refused with both words named, in the order of the catalog whatever order the rule wrote them.
    /// </summary>
    [Fact]
    public void TwoWaysAreRefusedWithBothWordsInTheOrderOfTheCatalog()
    {
        var counterWriter = new StubWriter("widget", "counter").Keeping(Number(1));
        var bracesWriter = new StubWriter("widget", "braces").Keeping(Flag(false));
        var wroteBracesFirst = Conditions(Condition("braces", Comparison.Is, Flag(true)), Condition("counter", Comparison.Is, Number(3)));
        var wroteCounterFirst = Conditions(Condition("counter", Comparison.Is, Number(3)), Condition("braces", Comparison.Is, Flag(true)));
        var artifact = ArtifactOf("widget", Prop("counter", Number(3)), Prop("braces", Flag(true)));
        var catalog = CatalogOf(Writers(bracesWriter, counterWriter), PlainForms());
        var expected = "this can be changed in more than one way (`counter`, `braces`) and the rule does not say which";

        var first = Decide(Forbidding("widget", wroteBracesFirst), artifact, catalog);
        var second = Decide(Forbidding("widget", wroteCounterFirst), artifact, catalog);

        Assert.False(first.IsFix);
        Assert.Equal(expected, first.Reason);
        Assert.Equal(expected, second.Reason);
    }

    /// <summary>
    /// A where with no writer at all gives no fix and names its word.
    /// </summary>
    [Fact]
    public void AWhereWithNoWriterNamesItsWord()
    {
        var rule = Forbidding("widget", Conditions(Condition("parameterCount", Comparison.AtLeast, Number(2))));
        var artifact = ArtifactOf("widget", Prop("parameterCount", Number(4)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("`parameterCount` cannot be changed automatically", decision.Reason);
    }

    /// <summary>
    /// A property whose writer cannot reach a value the where refuses is not a way.
    /// </summary>
    [Fact]
    public void APropertyThatCannotReachAValueTheWhereRefusesIsNotAWay()
    {
        var sizeWriter = new StubWriter("widget", "size").Keeping(Number(2));
        var counterWriter = new StubWriter("widget", "counter").Keeping(Number(1));
        var where = Conditions(Condition("size", Comparison.Is, Number(2)), Condition("counter", Comparison.Is, Number(3)));
        var rule = Forbidding("widget", where);
        var artifact = ArtifactOf("widget", Prop("size", Number(2)), Prop("counter", Number(3)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(sizeWriter, counterWriter), PlainForms()));

        Assert.True(decision.IsFix);
        Assert.Same(counterWriter, decision.Steps[0].Writer);
    }

    /// <summary>
    /// When the only reachable value meets the where, the sentence says what the writer can become and what the rule asks.
    /// </summary>
    [Fact]
    public void TheOnlyReachableValueThatMeetsTheWhereGivesNoFix()
    {
        var writer = new StubWriter("widget", "size").Keeping(Number(2));
        var rule = Forbidding("widget", Conditions(Condition("size", Comparison.Is, Number(2))));
        var artifact = ArtifactOf("widget", Prop("size", Number(2)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("`size` can only become 2; the rule asks: size is 2", decision.Reason);
    }

    /// <summary>
    /// An open word has no value to change to when the rule forbids: the rule names the values it refuses, not one to write.
    /// </summary>
    [Fact]
    public void AnOpenWordOfAForbiddingRuleHasNoValueNamed()
    {
        var writer = new StubWriter("widget", "name") { IsOpenWord = true }.Keeping(Text("Beta"));
        var rule = Forbidding("widget", Conditions(Condition("name", Comparison.Is, Text("Beta"))));
        var artifact = ArtifactOf("widget", Prop("name", Text("Beta")));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("the rule does not name a value for `name`", decision.Reason);
    }

    /// <summary>
    /// The writer's own reason for a place is the reason of the decision.
    /// </summary>
    [Fact]
    public void TheWritersOwnReasonIsTheReasonOfTheDecision()
    {
        var writer = new StubWriter("widget", "label") { Reason = "the label is written in a place the fix cannot reach" };
        var rule = Forbidding("widget", Conditions(Condition("label", Comparison.Is, Text("x"))));
        var artifact = ArtifactOf("widget", Prop("label", Text("x")));

        var decision = Decide(rule, artifact, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("the label is written in a place the fix cannot reach", decision.Reason);
    }

    /// <summary>
    /// A rule with no where on a type that is not a construct forbids every one of them: nothing can change.
    /// </summary>
    [Fact]
    public void ARuleWithNoWhereOnANonConstructForbidsEveryOne()
    {
        var rule = Forbidding("widget", NoConditions);
        var artifact = ArtifactOf("widget", Prop("size", Number(2)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(), PlainForms()));

        Assert.False(decision.IsFix);
        Assert.Equal("the rule forbids every widget: there is nothing a fix can change", decision.Reason);
    }

    /// <summary>
    /// A construct whose kind has a plain form is written as that plain form.
    /// </summary>
    [Fact]
    public void AConstructWithAPlainFormIsWrittenAsIt()
    {
        var plainForm = new StubPlainForm("lambda");
        var rule = Forbidding(ConstructType.Name, Conditions(Condition(ConstructType.Kind, Comparison.Is, Text("lambda"))));
        var artifact = ArtifactOf(ConstructType.Name, Prop(ConstructType.Kind, Text("lambda")));

        var decision = Decide(rule, artifact, CatalogOf(Writers(), PlainForms(plainForm)));

        Assert.True(decision.IsFix);
        Assert.Single(decision.Steps);
        Assert.Same(plainForm, decision.Steps[0].PlainForm);
        Assert.Null(decision.Steps[0].Writer);
    }

    /// <summary>
    /// A construct whose kind has no plain form gives no fix and names the kind.
    /// </summary>
    [Fact]
    public void AConstructWhoseKindHasNoPlainFormNamesTheKind()
    {
        var rule = Forbidding(ConstructType.Name, Conditions(Condition(ConstructType.Kind, Comparison.Is, Text("lambda"))));
        var artifact = ArtifactOf(ConstructType.Name, Prop(ConstructType.Kind, Text("lambda")));

        var decision = Decide(rule, artifact, CatalogOf(Writers(), PlainForms(new StubPlainForm("coalesce"))));

        Assert.False(decision.IsFix);
        Assert.Equal("`lambda` has no plain form", decision.Reason);
    }

    /// <summary>
    /// The plain form of a construct counts as a way beside the properties of its where.
    /// </summary>
    [Fact]
    public void ThePlainFormCountsAsAWayBesideAProperty()
    {
        var linesWriter = new StubWriter(ConstructType.Name, "lines").Keeping(Number(1));
        var where = Conditions(Condition(ConstructType.Kind, Comparison.Is, Text("lambda")), Condition("lines", Comparison.AtLeast, Number(3)));
        var rule = Forbidding(ConstructType.Name, where);
        var artifact = ArtifactOf(ConstructType.Name, Prop(ConstructType.Kind, Text("lambda")), Prop("lines", Number(4)));

        var decision = Decide(rule, artifact, CatalogOf(Writers(linesWriter), PlainForms(new StubPlainForm("lambda"))));

        Assert.False(decision.IsFix);
        Assert.Equal("this can be changed in more than one way (`lambda`, `lines`) and the rule does not say which", decision.Reason);
    }
}