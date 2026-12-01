using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of a local declaration of several variables, on the text of a pass of the fix.
/// </summary>
public sealed class MultipleVariablesFormTests
{
    private static WriterTrial Try(string text)
    {
        return WriterTrial.Run(text, ForbidKind("T-A", "multiple-variables"));
    }

    /// <summary>
    /// A constant of two variables becomes two constants, each with the modifier and the type.
    /// </summary>
    [Fact]
    public void AConstantOfTwoVariablesBecomesTwoConstants()
    {
        var text = InMethod("        const int a = 1, b = 2;");
        var expected = InMethod("        const int a = 1;", "        const int b = 2;");

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Equal(1, trial.Written);
        Assert.Empty(trial.Reasons);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// A reference local keeps its modifier and its type in each declaration, and the variables keep their own initializers.
    /// </summary>
    [Fact]
    public void AReferenceLocalKeepsItsModifierAndItsTypeInEachDeclaration()
    {
        var text = InMethod("        ref int p = ref x, q = ref x;");
        var expected = InMethod("        ref int p = ref x;", "        ref int q = ref x;");

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// A file indented with tabs and ended with carriage returns gets both in the new declarations.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(InMethod("        int a = F(1, 2), b = 3, c;")));
        var expected = WithCrLf(WithTabs(InMethod("        int a = F(1, 2);", "        int b = 3;", "        int c;")));

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// The variables of a for statement are not a local declaration: nothing is reported, and the text is left as it is.
    /// </summary>
    [Fact]
    public void TheVariablesOfAForStatementAreLeftAlone()
    {
        var text = InMethod("        for (int i = 0, j = 0; i < x; i++)", "            F(i, j);");

        var fixedCode = Fix(text, ForbidKind("T-A", "multiple-variables"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A comment between the variables stays where it is, so the declaration is left as it is, and the reason is said.
    /// </summary>
    [Fact]
    public void ACommentBetweenTheVariablesLeavesTheDeclarationAlone()
    {
        var text = InMethod("        int a = 1, // the second", "            b = 2;");

        var trial = Try(text);

        Assert.Equal(text, trial.Text);
        Assert.Equal("a comment or a directive sits between the variables", trial.Reasons[0]);
    }

    /// <summary>
    /// A declaration that does not start its line is left as it is, and the reason is said.
    /// </summary>
    [Fact]
    public void ADeclarationThatDoesNotStartItsLineIsLeftAlone()
    {
        var text = InMethod("        if (a) { int p = 1, q = 2; }");

        var trial = Try(text);

        Assert.Equal(text, trial.Text);
        Assert.Equal("the declaration does not start its line", trial.Reasons[0]);
    }
}