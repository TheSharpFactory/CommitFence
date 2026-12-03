using CF.Analysis;
using CF.Core.Rules;
using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A rule whose where and require name the same word: the rule itself says what the word must be, so the fix gives it that value
/// and the place leaves the where. Both rules are written for the test.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class SameWordRuleTests
{
    private static RuleDefinition ElseStatementMustBeBlock()
    {
        var where = Conditions(Condition("elseBody", Comparison.Is, Text("statement")));
        var require = Conditions(Condition("elseBody", Comparison.Is, Text("block")));

        return Requiring("T-ELSE", "if-statement", where, require);
    }

    private static RuleDefinition PrivateFieldMustWriteNoAccess()
    {
        var where = Conditions(Condition("writtenAccess", Comparison.Is, Text("private")));
        var require = Conditions(Condition("writtenAccess", Comparison.Is, Text("none")));

        return Requiring("T-ACCESS", "field", where, require);
    }

    /// <summary>
    /// An else with one statement under a rule that looks only at such an else and requires a block gets its braces.
    /// </summary>
    [Fact]
    public void AnElseOfOneStatementGetsItsBracesWhenTheRuleLooksAtThatElseAndRequiresABlock()
    {
        var rule = ElseStatementMustBeBlock();
        var text = InMethod("        if (a)", "            F();", "        else", "            H();");
        var expected = InMethod("        if (a)", "            F();", "        else", "        {", "            H();", "        }");

        var fixedCode = Fix(text, rule);

        Assert.True(CodeAnalyzer.CanFix(rule));
        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A private field under a rule that looks only at private fields and requires no written access loses the word private.
    /// </summary>
    [Fact]
    public void APrivateFieldLosesItsAccessWordWhenTheRuleLooksAtPrivateFieldsAndRequiresNone()
    {
        var rule = PrivateFieldMustWriteNoAccess();
        var text = Lines("class A", "{", "    private int _x;", "", "    public int Y;", "}");
        var expected = Lines("class A", "{", "    int _x;", "", "    public int Y;", "}");

        var fixedCode = Fix(text, rule);

        Assert.True(CodeAnalyzer.CanFix(rule));
        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A method with no access word, under a rule that looks only at such methods and requires the declared access to be public,
    /// gets the word public: writing it changes the written access too, which the where reads, and the fix is still accepted.
    /// </summary>
    [Fact]
    public void AMethodWithoutAnAccessWordGetsPublicWhenTheRuleLooksAtWrittenAccessAndRequiresDeclaredAccess()
    {
        var where = Conditions(Condition("writtenAccess", Comparison.Is, Text("none")));
        var rule = Requiring("T-A", "method", where, Conditions(Condition("declaredAccess", Comparison.Is, Text("public"))));
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    public void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, rule);

        Assert.True(CodeAnalyzer.CanFix(rule));
        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A field with no modifier, under a rule that looks only at such fields and requires the written access to be private, gets
    /// the word private: writing it changes the modifiers too, which the where reads, and the fix is still accepted.
    /// </summary>
    [Fact]
    public void AFieldWithoutModifiersGetsPrivateWhenTheRuleLooksAtModifiersAndRequiresWrittenAccess()
    {
        var where = Conditions(Condition("modifiers", Comparison.Is, Text(string.Empty)));
        var rule = Requiring("T-A", "field", where, Conditions(Condition("writtenAccess", Comparison.Is, Text("private"))));
        var text = Lines("class A", "{", "    int _x;", "}");
        var expected = Lines("class A", "{", "    private int _x;", "}");

        var fixedCode = Fix(text, rule);

        Assert.True(CodeAnalyzer.CanFix(rule));
        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }
}