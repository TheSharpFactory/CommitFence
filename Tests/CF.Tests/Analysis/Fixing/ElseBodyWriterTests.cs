using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of what follows the last else of an if statement, in both directions, on the text the fix is given.
/// </summary>
public sealed class ElseBodyWriterTests
{
    /// <summary>
    /// In a chain of if, else if and else, only the body of the last else is wrapped.
    /// </summary>
    [Fact]
    public void OnlyTheBodyOfTheLastElseOfAChainIsWrapped()
    {
        var text = InMethod("        if (a)", "            F();", "        else if (b)", "            G();", "        else", "            H();");
        var expected = InMethod("        if (a)", "            F();", "        else if (b)", "            G();", "        else", "        {", "            H();", "        }");

        var fixedCode = Fix(text, ElseBody("T-A", "block"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 7 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// The braces of the body of an else that holds one statement are taken away.
    /// </summary>
    [Fact]
    public void TheBracesOfAnElseThatHoldsOneStatementAreTakenAway()
    {
        var text = InMethod("        if (a)", "            F();", "        else", "        {", "            H();", "        }");
        var expected = InMethod("        if (a)", "            F();", "        else", "            H();");

        var fixedCode = Fix(text, ElseBody("T-A", "statement"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A file indented with tabs and ended with carriage returns gets the braces laid out the same way.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(InMethod("        if (a) F();", "        else H();")));
        var expected = WithCrLf(WithTabs(InMethod("        if (a) F();", "        else", "        {", "            H();", "        }")));

        var fixedCode = Fix(text, ElseBody("T-A", "block"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// An else that holds one if statement is left as it is under a rule that asks for one statement, because the else would
    /// become an else if, and the reason is said.
    /// </summary>
    [Fact]
    public void AnElseThatHoldsOneIfStatementKeepsItsBraces()
    {
        var text = InMethod("        if (a) F();", "        else { if (c) G(); }");

        var fixedCode = Fix(text, ElseBody("T-A", "statement"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal("the braces cannot be taken away here: the one statement is an if, and the else would become an else if", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comment beside the braces of an else keeps them, and the reason is said.
    /// </summary>
    [Fact]
    public void ACommentBesideTheBracesOfAnElseKeepsThem()
    {
        var text = InMethod("        if (a) F();", "        else", "        { // the rest", "            H();", "        }");

        var fixedCode = Fix(text, ElseBody("T-A", "statement"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the braces cannot be taken away here: a comment sits beside the braces", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// An if statement that has no else, and one whose else holds an if statement, are not reached by the writer.
    /// </summary>
    [Fact]
    public void AnIfWithoutElseAndAnElseIfAreNotReached()
    {
        var text = InMethod("        if (a) F();", "        if (b) G(); else if (c) H();");

        var fixedCode = Fix(text, ElseBodyOfAnyIf("T-A", "block"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the if statement has no else", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the else holds an if statement, which makes it an else if", fixedCode.NotFixed[1].Reason);
    }

    /// <summary>A space keeps the else and its body separate when the opening brace touches the first token.</summary>
    /// <param name="statement">The original else clause.</param>
    [Theory]
    [InlineData("else {F();}")]
    [InlineData("else{F();}")]
    public void RemovingBracesKeepsElseSeparateFromItsBody(string statement)
    {
        var text = InMethod("        if(a) G();", "        " + statement);
        var expected = InMethod("        if(a) G();", "        else F();");

        var fixedCode = Fix(text, ElseBody("T-A", "statement"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Single(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }
}