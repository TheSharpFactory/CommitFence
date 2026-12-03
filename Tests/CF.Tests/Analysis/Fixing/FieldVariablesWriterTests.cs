using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the number of variables of a field declaration, on the text the fix is given.
/// </summary>
public sealed class FieldVariablesWriterTests
{
    /// <summary>
    /// A declaration of three variables becomes three declarations, each with the attribute, the modifiers, the type and its own
    /// initializer.
    /// </summary>
    [Fact]
    public void ADeclarationOfThreeVariablesBecomesThreeCompleteDeclarations()
    {
        var text = Lines("class A", "{", "    [NonSerialized] private static readonly int a = 1, b = 2, c;", "}");
        var expected = Lines("class A", "{", "    [NonSerialized] private static readonly int a = 1;", "    [NonSerialized] private static readonly int b = 2;", "    [NonSerialized] private static readonly int c;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// The attribute on its own line, the commas inside it and inside the initializers, the tabs and the carriage returns all
    /// stay as the file has them, and the documentation comment stays above the first declaration only.
    /// </summary>
    [Fact]
    public void AttributesOnTheirOwnLinesAndCommasInsideTheTokensStayAsTheFileHasThem()
    {
        var text = WithCrLf(WithTabs(Lines("class A", "{", "    /// <summary>The ranges.</summary>", "    [Range(1, 2)]", "    private int a = F(1, 2), b = G(3, 4);", "}")));
        var expected = WithCrLf(WithTabs(Lines("class A", "{", "    /// <summary>The ranges.</summary>", "    [Range(1, 2)]", "    private int a = F(1, 2);", "    [Range(1, 2)]", "    private int b = G(3, 4);", "}")));

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A declaration with the variables on separate lines becomes one declaration for each, laid out the same.
    /// </summary>
    [Fact]
    public void VariablesOnSeparateLinesBecomeSeparateDeclarations()
    {
        var text = Lines("class A", "{", "    private int a = 1,", "        b = 2;", "}");
        var expected = Lines("class A", "{", "    private int a = 1;", "    private int b = 2;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A rule that allows at most two variables is met by one, so a declaration of three is split.
    /// </summary>
    [Fact]
    public void ARuleThatAllowsAtMostTwoIsMetByOne()
    {
        var text = Lines("class A", "{", "    int a, b, c;", "}");
        var expected = Lines("class A", "{", "    int a;", "    int b;", "    int c;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.AtMost, 2));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A rule that asks for exactly two variables cannot be met, because the writer only reaches one, and the reason is said.
    /// </summary>
    [Fact]
    public void ARuleThatAsksForTwoVariablesGetsNoFixAndTheSentence()
    {
        var text = Lines("class A", "{", "    int a, b, c;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 2));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.StartsWith("`variables` can only become 1; the rule asks:", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A fixed-size buffer is left as it is, and the reason is said.
    /// </summary>
    [Fact]
    public void AFixedSizeBufferIsLeftAlone()
    {
        var text = Lines("unsafe struct S", "{", "    fixed byte A[4], B[8];", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the field is a fixed-size buffer", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comment between the variables stays where it is, so the declaration is left as it is.
    /// </summary>
    [Fact]
    public void ACommentBetweenTheVariablesLeavesTheDeclarationAlone()
    {
        var text = Lines("class A", "{", "    int a = 1, /* the second */ b = 2;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("a comment or a directive sits between the variables", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comment among the modifiers and the type would be written again, so the declaration is left as it is.
    /// </summary>
    [Fact]
    public void ACommentAmongTheModifiersAndTheTypeLeavesTheDeclarationAlone()
    {
        var text = Lines("class A", "{", "    private /* the kind */ int a, b;", "}");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("a comment or a directive sits among the attributes, the modifiers or the type, and would be repeated", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A field that does not start its line is left as it is.
    /// </summary>
    [Fact]
    public void AFieldThatDoesNotStartItsLineIsLeftAlone()
    {
        var text = Lines("class A { int a, b; }");

        var fixedCode = Fix(text, Variables("T-A", Comparison.Is, 1));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the declaration does not start its line", fixedCode.NotFixed[0].Reason);
    }
}