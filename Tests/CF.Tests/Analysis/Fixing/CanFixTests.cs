using CF.Analysis;
using CF.Analysis.Catalog.Types;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Whether a fix is worth looking for, told from the rule and the writers alone.
/// </summary>
public sealed class CanFixTests
{
    /// <summary>
    /// A rule that requires is worth it when its property has a writer that can reach a value the rule accepts.
    /// </summary>
    [Fact]
    public void ARequiringRuleWithAWriterThatReachesAnAcceptedValueCanBeFixed()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(1));
        var rule = Requiring("widget", NoConditions, Conditions(Condition("variables", Comparison.AtMost, Number(2))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(canFix);
    }

    /// <summary>
    /// A rule that requires is not worth it when one required word has no writer.
    /// </summary>
    [Fact]
    public void ARequiringRuleWithAWordThatHasNoWriterCannotBeFixed()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(1));
        var require = Conditions(Condition("variables", Comparison.AtMost, Number(2)), Condition("parameterCount", Comparison.AtMost, Number(3)));
        var rule = Requiring("widget", NoConditions, require);

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(canFix);
    }

    /// <summary>
    /// A rule that requires is not worth it when the only value the writer could reach does not meet the rule.
    /// </summary>
    [Fact]
    public void ARequiringRuleWhoseOnlyReachableValueDoesNotMeetItCannotBeFixed()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(1));
        var rule = Requiring("widget", NoConditions, Conditions(Condition("variables", Comparison.Is, Number(2))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(canFix);
    }

    /// <summary>
    /// A value that meets the require condition but breaks a where condition on the same property counts when no value meets
    /// both: the rule itself says what the word must be.
    /// </summary>
    [Fact]
    public void ARequiringRuleWhoseOnlyReachableValueMeetsTheRequireAndBreaksAWhereCanBeFixed()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(9));
        var where = Conditions(Condition("variables", Comparison.AtMost, Number(4)));
        var rule = Requiring("widget", where, Conditions(Condition("variables", Comparison.AtLeast, Number(3))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(canFix);
    }

    /// <summary>
    /// A value that meets neither the require nor the where does not count, even when the rule names the property twice.
    /// </summary>
    [Fact]
    public void ARequiringRuleWhoseOnlyReachableValueDoesNotMeetTheRequireCannotBeFixedWhateverItsWhere()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(1));
        var where = Conditions(Condition("variables", Comparison.AtMost, Number(4)));
        var rule = Requiring("widget", where, Conditions(Condition("variables", Comparison.AtLeast, Number(3))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(canFix);
    }

    /// <summary>
    /// The two rules a person writes with one word in the where and in the require are fixable with the writers of the product.
    /// </summary>
    [Fact]
    public void ARuleWhoseWhereAndRequireNameTheSameWordCanBeFixedWithTheWritersOfTheProduct()
    {
        var elseBody = Requiring("if-statement", Conditions(Condition("elseBody", Comparison.Is, Text("statement"))), Conditions(Condition("elseBody", Comparison.Is, Text("block"))));
        var access = Requiring("field", Conditions(Condition("writtenAccess", Comparison.Is, Text("private"))), Conditions(Condition("writtenAccess", Comparison.Is, Text("none"))));

        Assert.True(CodeAnalyzer.CanFix(elseBody));
        Assert.True(CodeAnalyzer.CanFix(access));
    }

    /// <summary>
    /// A rule that forbids is worth it when one property of its where can reach a value the where refuses.
    /// </summary>
    [Fact]
    public void AForbiddingRuleWithOneWayCanBeFixed()
    {
        var writer = new StubWriter("widget", "counter").Keeping(Number(1));
        var where = Conditions(Condition("counter", Comparison.Is, Number(3)), Condition("parameterCount", Comparison.AtLeast, Number(2)));
        var rule = Forbidding("widget", where);

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.True(canFix);
    }

    /// <summary>
    /// A rule that forbids is not worth it when no word of its where has a writer.
    /// </summary>
    [Fact]
    public void AForbiddingRuleWithAWordThatHasNoWriterCannotBeFixed()
    {
        var rule = Forbidding("widget", Conditions(Condition("parameterCount", Comparison.AtLeast, Number(2))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(), PlainForms()));

        Assert.False(canFix);
    }

    /// <summary>
    /// A rule that forbids is not worth it when the writer's only value meets the where.
    /// </summary>
    [Fact]
    public void AForbiddingRuleWhoseOnlyReachableValueMeetsTheWhereCannotBeFixed()
    {
        var writer = new StubWriter("widget", "variables").Keeping(Number(2));
        var rule = Forbidding("widget", Conditions(Condition("variables", Comparison.Is, Number(2))));

        var canFix = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(writer), PlainForms()));

        Assert.False(canFix);
    }

    /// <summary>
    /// A rule that forbids a construct is worth it when the kind its where names has a plain form, and not when it has none.
    /// </summary>
    [Fact]
    public void AForbiddingRuleOfAConstructCanBeFixedWhenItsKindHasAPlainForm()
    {
        var rule = Forbidding(ConstructType.Name, Conditions(Condition(ConstructType.Kind, Comparison.IsOneOf, Text("lambda"), Text("coalesce"))));

        var withPlainForm = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(), PlainForms(new StubPlainForm("coalesce"))));
        var withoutPlainForm = CodeAnalyzer.CanFix(rule, CatalogOf(Writers(), PlainForms(new StubPlainForm("tuple"))));

        Assert.True(withPlainForm);
        Assert.False(withoutPlainForm);
    }

    /// <summary>
    /// The answer for a construct is the one the decision gives: it takes the plain form of the kind of each construct whatever the
    /// where says, so a where that excludes a kind, matches kinds by a pattern, or says nothing of the kind leaves kinds with a
    /// plain form, and the rule can be fixed.
    /// </summary>
    [Fact]
    public void AForbiddingRuleOfAConstructCanBeFixedWhenSomeKindWithAPlainFormMeetsItsWhere()
    {
        var isNot = Forbidding(ConstructType.Name, Conditions(Condition(ConstructType.Kind, Comparison.IsNot, Text("lambda"))));
        var matches = Forbidding(ConstructType.Name, Conditions(Condition(ConstructType.Kind, Comparison.Matches, Text("this-*"))));
        var nothingSaid = Forbidding(ConstructType.Name, NoConditions);

        Assert.True(CodeAnalyzer.CanFix(isNot));
        Assert.True(CodeAnalyzer.CanFix(matches));
        Assert.True(CodeAnalyzer.CanFix(nothingSaid));
    }

    /// <summary>
    /// A where that names a kind with a plain form in one condition and a kind without one in another allows no kind at all: the
    /// rule cannot be fixed.
    /// </summary>
    [Fact]
    public void AForbiddingRuleOfAConstructWhoseConditionsOnTheKindAllowNoKindWithAPlainFormCannotBeFixed()
    {
        var where = Conditions(
            Condition(ConstructType.Kind, Comparison.IsOneOf, Text("this-access"), Text("lambda")),
            Condition(ConstructType.Kind, Comparison.Is, Text("lambda")));
        var rule = Forbidding(ConstructType.Name, where);

        Assert.False(CodeAnalyzer.CanFix(rule));
    }

    /// <summary>
    /// The product's own catalog has writers for the words it can write, and for no other: a made-up word is not one.
    /// </summary>
    [Fact]
    public void WithTheProductsOwnCatalogOnlyTheWordsItCanWriteCanBeFixed()
    {
        var madeUp = Requiring("widget", NoConditions, Conditions(Condition("variables", Comparison.AtMost, Number(2))));
        var madeUpForbidding = Forbidding("widget", Conditions(Condition("variables", Comparison.Is, Number(2))));
        var braces = Requiring("if-statement", NoConditions, Conditions(Condition("braces", Comparison.Is, Flag(true))));
        var parameters = Requiring("method", NoConditions, Conditions(Condition("parameterCount", Comparison.AtMost, Number(3))));

        Assert.False(CodeAnalyzer.CanFix(madeUp));
        Assert.False(CodeAnalyzer.CanFix(madeUpForbidding));
        Assert.True(CodeAnalyzer.CanFix(braces));
        Assert.False(CodeAnalyzer.CanFix(parameters));
    }
}