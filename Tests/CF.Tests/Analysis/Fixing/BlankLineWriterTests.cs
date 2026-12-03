using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the empty line above a statement, in both directions, on the text the fix is given.
/// </summary>
public sealed class BlankLineWriterTests
{
    /// <summary>
    /// An empty line goes above the comments that belong to the statement, not between them and the statement.
    /// </summary>
    [Fact]
    public void AnEmptyLineIsAddedAboveTheStatementAndTheCommentsThatBelongToIt()
    {
        var text = InMethod("        var y = x + 1;", "        // the result", "        // of the work", "        return y;");
        var expected = InMethod("        var y = x + 1;", string.Empty, "        // the result", "        // of the work", "        return y;");

        var fixedCode = Fix(text, BlankLine("T-A", "return", true));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 8 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// Every empty line between the statement and what comes before is taken away, and the comments stay.
    /// </summary>
    [Fact]
    public void TheEmptyLinesBetweenTheStatementAndWhatComesBeforeAreTakenAway()
    {
        var text = InMethod("        if (x == 0)", "            return 0;", string.Empty, string.Empty, "        // the rest", string.Empty, "        return x;");
        var expected = InMethod("        if (x == 0)", "            return 0;", "        // the rest", "        return x;");

        var fixedCode = Fix(text, BlankLine("T-A", "return", false));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 11 }, fixedCode.Fixed);
    }

    /// <summary>
    /// The new line gets the line ending of the line it follows, here a carriage return and a line feed.
    /// </summary>
    [Fact]
    public void TheNewLineHasTheLineEndingOfTheFile()
    {
        var text = WithCrLf(InMethod("        var y = x + 1;", "        return y;"));
        var expected = WithCrLf(InMethod("        var y = x + 1;", string.Empty, "        return y;"));

        var fixedCode = Fix(text, BlankLine("T-A", "return", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A statement that shares its line with another is left alone, and the reason is said.
    /// </summary>
    [Fact]
    public void AStatementThatDoesNotStartItsLineIsLeftAlone()
    {
        var text = InMethod("        var y = x + 1; return y;");

        var fixedCode = Fix(text, BlankLine("T-A", "return", true));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal(24, fixedCode.NotFixed[0].Column);
        Assert.Equal("the statement does not start its line", fixedCode.NotFixed[0].Reason);
    }
}