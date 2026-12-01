using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the braces of an if body, in both directions, on the text the fix is given.
/// </summary>
public sealed class IfBracesWriterTests
{
    private static string KnRFile(params string[] body)
    {
        return Lines("class A {", "    int M(bool a, bool b, bool c, int x) {", string.Join("\n", body), "    }", "}");
    }

    /// <summary>
    /// A body on its own line is wrapped, the brace on a line of its own as the file's first braced block has it.
    /// </summary>
    [Fact]
    public void ABodyOnItsOwnLineIsWrappedWithTheBraceOnALineOfItsOwn()
    {
        var text = InMethod("        if (a)", "            F();");
        var expected = InMethod("        if (a)", "        {", "            F();", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A file whose first braced block has its brace at the end of the line gets the new brace there.
    /// </summary>
    [Fact]
    public void AFileWithTheBraceAtTheEndOfTheLineGetsTheNewBraceThere()
    {
        var text = KnRFile("        if (a)", "            F();");
        var expected = KnRFile("        if (a) {", "            F();", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A body on the line of the condition goes to lines of its own, one step deeper than the line of the place.
    /// </summary>
    [Fact]
    public void ABodyOnTheLineOfTheConditionGoesToLinesOfItsOwn()
    {
        var text = InMethod("        if (a) F();");
        var expected = InMethod("        if (a)", "        {", "            F();", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A body on the line of the condition, with an else after it, leaves the else on a line of its own after the brace.
    /// </summary>
    [Fact]
    public void AnElseAfterABodyOnTheLineOfTheConditionStaysAfterTheBrace()
    {
        var text = InMethod("        if (a) F(); else G();");
        var expected = InMethod("        if (a)", "        {", "            F();", "        }", "        else G();");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A file indented with tabs gets tabs, and a file with carriage returns gets them.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(InMethod("        if (a) F();")));
        var expected = WithCrLf(WithTabs(InMethod("        if (a)", "        {", "            F();", "        }")));

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A comment between the condition and the body stays where it is: the braces go beside the body on its line.
    /// </summary>
    [Fact]
    public void ACommentBetweenTheConditionAndTheBodyKeepsItsPlace()
    {
        var text = InMethod("        if (a) /* note */ F();");
        var expected = InMethod("        if (a) /* note */ { F(); }");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// Braces are taken away from a body of one statement: the brace line goes, the body stays.
    /// </summary>
    [Fact]
    public void TheBracesOfABodyOfOneStatementAreTakenAway()
    {
        var text = InMethod("        if (a)", "        {", "            F();", "        }");
        var expected = InMethod("        if (a)", "            F();");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A brace at the end of the line goes with the space before it, and an else on the closing line keeps its own line.
    /// </summary>
    [Fact]
    public void TheBracesOfAFileWithTheBraceAtTheEndOfTheLineAreTakenAway()
    {
        var text = KnRFile("        if (a) {", "            F();", "        } else {", "            G();", "        }");
        var expected = KnRFile("        if (a)", "            F();", "        else {", "            G();", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// Braces on the line of the body go with the space beside them.
    /// </summary>
    [Fact]
    public void TheBracesOnTheLineOfTheBodyAreTakenAway()
    {
        var text = InMethod("        if (a) { F(); }");
        var expected = InMethod("        if (a) F();");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// An if without braces inside an if without braces: both are fixed in one call, in two passes.
    /// </summary>
    [Fact]
    public void AnIfInsideAnIfWithoutBracesIsFixedInTwoPasses()
    {
        var text = InMethod("        if (a)", "            if (b)", "                F();");
        var expected = InMethod("        if (a)", "        {", "            if (b)", "            {", "                F();", "            }", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 6 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A body that is a declaration cannot stand without braces: the place is left alone, with the reason.
    /// </summary>
    [Fact]
    public void ABodyThatIsADeclarationKeepsItsBraces()
    {
        var text = InMethod("        if (a)", "        {", "            var y = 1;", "        }");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the braces cannot be taken away here: a declaration cannot be the body without braces", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A body that is a labeled statement or a local function keeps its braces too.
    /// </summary>
    [Fact]
    public void ABodyThatIsALabeledStatementOrALocalFunctionKeepsItsBraces()
    {
        var labeled = InMethod("        if (a)", "        {", "            done: F();", "        }");
        var local = InMethod("        if (a)", "        {", "            void L() { }", "        }");

        var fromLabeled = Fix(labeled, IfBraces("T-A", false));
        var fromLocal = Fix(local, IfBraces("T-A", false));

        Assert.Equal("the braces cannot be taken away here: a labeled statement cannot be the body without braces", fromLabeled.NotFixed[0].Reason);
        Assert.Equal("the braces cannot be taken away here: a local function cannot be the body without braces", fromLocal.NotFixed[0].Reason);
        Assert.Equal(labeled, fromLabeled.Text);
        Assert.Equal(local, fromLocal.Text);
    }

    /// <summary>
    /// A body of several statements, or of none, is not one statement.
    /// </summary>
    [Fact]
    public void ABodyOfSeveralStatementsOrNoneIsNotOneStatement()
    {
        var several = InMethod("        if (a)", "        {", "            F();", "            G();", "        }");
        var none = InMethod("        if (a)", "        {", "        }");

        var fromSeveral = Fix(several, IfBraces("T-A", false));
        var fromNone = Fix(none, IfBraces("T-A", false));

        Assert.Equal("the body is not one statement", fromSeveral.NotFixed[0].Reason);
        Assert.Equal("the body is not one statement", fromNone.NotFixed[0].Reason);
        Assert.Equal(several, fromSeveral.Text);
        Assert.Equal(none, fromNone.Text);
    }

    /// <summary>
    /// A body that ends in an if without else, when an else follows, keeps its braces: the else would change owner.
    /// </summary>
    [Fact]
    public void ABodyThatEndsInAnIfWithoutElseKeepsItsBracesWhenAnElseFollows()
    {
        var text = InMethod("        if (a) { while (b) if (c) F(); } else G();");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the braces cannot be taken away here: an else that follows would belong to the if inside", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comment beside the braces would be lost or moved: the place is left alone and the reason is said.
    /// </summary>
    [Fact]
    public void ACommentBesideTheBracesKeepsThemInPlace()
    {
        var text = InMethod("        if (a) // when it is on", "        {", "            F();", "        } // end of the branch");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the braces cannot be taken away here: a comment sits beside the braces", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>The closing brace next to an else can go without adding a space after the semicolon.</summary>
    [Fact]
    public void RemovingAnInlineClosingBraceKeepsTheElseSeparate()
    {
        var text = InMethod("        if(a) { F(); }", "        if(a) { F(); }else G();");
        var expected = InMethod("        if(a) F();", "        if(a) F();else G();");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 6 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }
}