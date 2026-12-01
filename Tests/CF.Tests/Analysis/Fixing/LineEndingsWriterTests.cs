using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of how the lines of a file end, on the text the fix is given. The texts have no line ending after their last line
/// and nothing before their first token, which is how a file is told apart from its parts.
/// </summary>
public sealed class LineEndingsWriterTests
{
    private static string Joined(string ending, params string[] lines)
    {
        return string.Join(ending, lines);
    }

    /// <summary>
    /// A file with mixed endings, indented with tabs, gets the line feed on every line.
    /// </summary>
    [Fact]
    public void AFileWithMixedEndingsGetsTheLineFeedOnEveryLine()
    {
        var text = "class A\r\n{\n\tint x;\r\n\r\n\tint y;\n}";
        var expected = Joined("\n", "class A", "{", "\tint x;", string.Empty, "\tint y;", "}");

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 1 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A file with mixed endings gets the carriage return and line feed on every line.
    /// </summary>
    [Fact]
    public void AFileWithMixedEndingsGetsTheCarriageReturnAndLineFeedOnEveryLine()
    {
        var text = "class A\r\n{\n    int x;\n\n    int y;\r\n}";
        var expected = Joined("\r\n", "class A", "{", "    int x;", string.Empty, "    int y;", "}");

        var fixedCode = Fix(text, LineEndings("T-A", "crlf"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A file that ends its lines with carriage returns and line feeds gets line feeds, and the other way round.
    /// </summary>
    [Fact]
    public void AFileChangesFromOneEndingToTheOtherInBothDirections()
    {
        var withLineFeeds = Joined("\n", "class A", "{", "    int x;", "}");
        var withBoth = Joined("\r\n", "class A", "{", "    int x;", "}");

        Assert.Equal(withLineFeeds, Fix(withBoth, LineEndings("T-A", "lf")).Text);
        Assert.Equal(withBoth, Fix(withLineFeeds, LineEndings("T-A", "crlf")).Text);
    }

    /// <summary>
    /// A line ended by a lone carriage return is a line ending as the reader counts it, and it changes too.
    /// </summary>
    [Fact]
    public void ALoneCarriageReturnIsALineEnding()
    {
        var text = "class A\r{\r    int x;\r}";
        var expected = Joined("\n", "class A", "{", "    int x;", "}");

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A verbatim string that spans lines keeps its line endings, so the file is left as it is and the reason is said.
    /// </summary>
    [Fact]
    public void AVerbatimStringThatSpansLinesLeavesTheFileAlone()
    {
        var text = "class A\r\n{\r\n    string s = @\"one\r\ntwo\";\r\n}";

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal("a string of the file spans lines", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A documentation comment holds its own line endings, so the file is left as it is and the reason is said.
    /// </summary>
    [Fact]
    public void ADocumentationCommentLeavesTheFileAlone()
    {
        var text = "class A\r\n{\r\n    /// <summary>The count.</summary>\r\n    int x;\r\n}";

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("a comment of the file holds a line ending", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A rule that allows two values on a file that has one of them has nothing to fix.
    /// </summary>
    [Fact]
    public void ARuleThatAllowsTwoValuesHasNothingToFixInAFileThatHasOne()
    {
        var text = Joined("\r\n", "class A", "{", "}");

        var fixedCode = Fix(text, LineEndingsOneOf("T-A", "lf", "crlf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A rule that allows two values on a file with mixed endings is given the one the file uses more.
    /// </summary>
    [Fact]
    public void ARuleThatAllowsTwoValuesGetsTheEndingTheFileUsesMore()
    {
        var text = "class A\r\n{\r\n    int x;\n}";
        var expected = Joined("\r\n", "class A", "{", "    int x;", "}");

        var fixedCode = Fix(text, LineEndingsOneOf("T-A", "lf", "crlf"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A file of one line has no line ending to write.
    /// </summary>
    [Fact]
    public void AFileOfOneLineHasNoLineEndingToWrite()
    {
        var text = "class A { }";

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the file has no line ending", fixedCode.NotFixed[0].Reason);
    }
}