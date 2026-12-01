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

    private static string EndingOf(string value)
    {
        return string.CompareOrdinal(value, "lf") == 0 ? "\n" : "\r\n";
    }

    private static string OtherEnding(string value)
    {
        return string.CompareOrdinal(value, "lf") == 0 ? "\r\n" : "\n";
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
    /// A file that starts with a comment and ends in a line ending is found again and changes, to either value.
    /// </summary>
    /// <param name="target">The value the rule requires.</param>
    [Theory]
    [InlineData("lf")]
    [InlineData("crlf")]
    public void AFileThatStartsWithACommentAndEndsInALineEndingChanges(string target)
    {
        var lines = new string[] { "// The file.", "using System;", string.Empty, "class A", "{", "    int x;", "}", string.Empty };

        var fixedCode = Fix(Joined(OtherEnding(target), lines), LineEndings("T-A", target));

        Assert.Equal(Joined(EndingOf(target), lines), fixedCode.Text);
        Assert.Equal(new int[] { 1 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A file with documentation comments and a comment between slash-star and star-slash over three lines changes, comments
    /// included, to either value.
    /// </summary>
    /// <param name="target">The value the rule requires.</param>
    [Theory]
    [InlineData("lf")]
    [InlineData("crlf")]
    public void AFileWithDocumentationCommentsAndABlockCommentChanges(string target)
    {
        var lines = new string[]
        {
            "class A",
            "{",
            "    /// <summary>The count",
            "    /// of things.</summary>",
            "    int x;",
            string.Empty,
            "    /* one",
            "       two",
            "       three */",
            "    int y;",
            "}",
            string.Empty
        };

        var fixedCode = Fix(Joined(OtherEnding(target), lines), LineEndings("T-A", target));

        Assert.Equal(Joined(EndingOf(target), lines), fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A file with region lines changes to either value: a change of one line ending for another moves no directive.
    /// </summary>
    /// <param name="target">The value the rule requires.</param>
    [Theory]
    [InlineData("lf")]
    [InlineData("crlf")]
    public void AFileWithRegionLinesChanges(string target)
    {
        var lines = new string[] { "class A", "{", "    int x;", "#region Members", "    int y;", "#endregion", "}", string.Empty };

        var fixedCode = Fix(Joined(OtherEnding(target), lines), LineEndings("T-A", target));

        Assert.Equal(Joined(EndingOf(target), lines), fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A verbatim string over two lines keeps its line ending, so the file is left as it is whichever the value, and the reason
    /// is said.
    /// </summary>
    /// <param name="target">The value the rule requires.</param>
    [Theory]
    [InlineData("lf")]
    [InlineData("crlf")]
    public void AFileWithAVerbatimStringOverTwoLinesIsLeftAlone(string target)
    {
        var lines = new string[] { "class A", "{", "    string s = @\"one", "two\";", "}", string.Empty };
        var text = Joined(OtherEnding(target), lines);

        var fixedCode = Fix(text, LineEndings("T-A", target));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal("a string of the file spans lines", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comment that holds the next line, the line separator or the paragraph separator would have that character written over,
    /// so the file is left as it is whichever the value, and the reason is said. Every kind of comment is looked at.
    /// </summary>
    /// <param name="separator">The character the language counts as the end of a line.</param>
    /// <param name="comment">The comment that holds it, the separator standing for the mark in it.</param>
    /// <param name="target">The value the rule requires.</param>
    [Theory]
    [InlineData("\u0085", "/* one|two */", "lf")]
    [InlineData("\u2028", "/* one|two */", "crlf")]
    [InlineData("\u2029", "/* one|two */", "lf")]
    [InlineData("\u2028", "/** <summary>one|two</summary> */", "crlf")]
    public void AFileWithACommentThatHoldsAnotherLineSeparatorIsLeftAlone(string separator, string comment, string target)
    {
        var lines = new string[] { "class A", "{", "    " + comment.Replace("|", separator), "    int x;", "}", string.Empty };
        var text = Joined(OtherEnding(target), lines);

        var fixedCode = Fix(text, LineEndings("T-A", target));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal("a comment of the file holds a line separator that is not CR or LF", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A verbatim string that holds the next line, the line separator or the paragraph separator is a string that spans lines:
    /// the file is left as it is, with the reason of the strings.
    /// </summary>
    /// <param name="separator">The character the language counts as the end of a line.</param>
    [Theory]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    public void AFileWithAVerbatimStringThatHoldsAnotherLineSeparatorIsLeftAlone(string separator)
    {
        var text = Joined("\r\n", "class A", "{", "    string s = @\"one" + separator + "two\";", "}", string.Empty);

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal("a string of the file spans lines", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A file with code switched by a symbol is left as it is: the line endings of the other branch cannot be seen.
    /// </summary>
    [Fact]
    public void AFileWithAConditionalDirectiveIsLeftAlone()
    {
        var text = Joined("\r\n", "class A", "{", "#if DEBUG", "    int x;", "#endif", "}", string.Empty);

        var fixedCode = Fix(text, LineEndings("T-A", "lf"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the file has code switched by a symbol", fixedCode.NotFixed[0].Reason);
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