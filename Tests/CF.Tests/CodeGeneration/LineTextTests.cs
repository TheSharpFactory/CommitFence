using System;
using System.Globalization;
using System.Text;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for lines and loose text (Lines.cs), including the replacement of a token written earlier.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class LineTextTests
{
    /// <summary>
    /// A line is a statement at the current indentation, ended with a semicolon unless it already ends in a semicolon or a
    /// comma; an empty line of text is just the semicolon.
    /// </summary>
    [Fact]
    public void ALineEndsWithASemicolonUnlessItAlreadyHasOneOrAComma()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Line("total = 5");
        CSharpFile.Line("count++;");
        CSharpFile.Line("first,");
        CSharpFile.Line(string.Empty);
        CSharpFile.Line((string)null);

        var expected = ExpectedText.Lines(
            "    total = 5;",
            "    count++;",
            "    first,",
            "    ;",
            "    ;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A line with a comment writes the statement, the semicolon rule and the comment after a space, two slashes and a space.
    /// </summary>
    [Fact]
    public void ALineWithACommentWritesTheCommentAfterTheStatement()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Line("steps++", "counts one more");
        CSharpFile.Line("done = true;", "already ended");
        CSharpFile.Line("item,", "keeps its comma");
        CSharpFile.Line(string.Empty, "nothing");

        var expected = ExpectedText.Lines(
            "    steps++; // counts one more",
            "    done = true; // already ended",
            "    item, // keeps its comma",
            "    ; // nothing");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An indented line is one level deeper than the current indentation.
    /// </summary>
    [Fact]
    public void AnIndentedLineIsOneLevelDeeperThanTheCurrentIndentation()
    {
        CSharpFile.Start(4);
        CSharpFile.LineIndented("alone()");
        CSharpFile.Indent();
        CSharpFile.LineIndented("deeper()");

        var expected = ExpectedText.Lines("    alone();", "        deeper();");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A line with no ending is written as given, and an empty line has no indentation.
    /// </summary>
    [Fact]
    public void ALineWithNoEndingIsWrittenAsGivenAndAnEmptyLineHasNoIndentation()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Indent();
        CSharpFile.LineNoEnding("label: // as is");
        CSharpFile.EmptyLine();
        CSharpFile.LineNoEnding(string.Empty);

        var expected = ExpectedText.Lines("        label: // as is", "", "        ");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Loose text is appended where the file is, a line is ended by CloseLine with the semicolon rule, and the ending can be
    /// given.
    /// </summary>
    [Fact]
    public void LooseTextIsAppendedWhereTheFileIsAndEndedByCloseLine()
    {
        CSharpFile.Start(4);
        CSharpFile.Append("alpha");
        CSharpFile.Append('-');
        CSharpFile.Append("beta");
        CSharpFile.CloseLine();
        CSharpFile.Indent();
        CSharpFile.AppendIndented("run(");
        CSharpFile.Append("gamma");
        CSharpFile.CloseLine(")");
        CSharpFile.AppendIndented("items = { delta");
        CSharpFile.CloseLine("},");
        CSharpFile.AppendIndented("epsilon = 1;");
        CSharpFile.CloseLine(null);
        CSharpFile.AppendIndented("zeta");
        CSharpFile.CloseLine(string.Empty);

        var expected = ExpectedText.Lines(
            "alpha-beta;",
            "    run(gamma);",
            "    items = { delta},",
            "    epsilon = 1;;",
            "    zeta;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Replace changes every match of a token in the text written so far, from left to right, and leaves the rest of the
    /// text as it is.
    /// </summary>
    [Fact]
    public void ReplaceChangesEveryMatchOfATokenFromLeftToRight()
    {
        CSharpFile.Start(4);
        CSharpFile.Line("var first = {token}");
        CSharpFile.Line("var second = {token} + {token}");
        CSharpFile.Replace("{token}", "value");

        var expected = ExpectedText.Lines("var first = value;", "var second = value + value;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Replace works when the new text is longer, shorter, empty or null, and does nothing when there is no match.
    /// </summary>
    [Fact]
    public void ReplaceWorksWithLongerShorterEmptyAndNullTextAndWithNoMatch()
    {
        CSharpFile.Start(4);
        CSharpFile.Line("a = @1 @2 @3 @4");
        CSharpFile.Replace("@1", "one hundred");
        CSharpFile.Replace("one hundred", "x");
        CSharpFile.Replace("@2", string.Empty);
        CSharpFile.Replace("@3", null);
        CSharpFile.Replace("missing", "never");

        Assert.Equal(ExpectedText.Lines("a = x   @4;"), CSharpFile.ToString());
    }

    /// <summary>
    /// Matches that overlap are replaced from left to right, so the second overlapping match is not found.
    /// </summary>
    [Fact]
    public void ReplaceDoesNotFindAMatchThatOverlapsTheOneBeforeIt()
    {
        CSharpFile.Start(4);
        CSharpFile.Line("aaa");
        CSharpFile.Replace("aa", "b");

        Assert.Equal(ExpectedText.Lines("ba;"), CSharpFile.ToString());
    }

    /// <summary>
    /// Replace with no text to find or an empty one is refused, and says which argument is wrong.
    /// </summary>
    [Fact]
    public void ReplaceRefusesATokenThatIsNullOrEmpty()
    {
        var nullToken = (ArgumentNullException)null;
        var emptyToken = (ArgumentException)null;

        CSharpFile.Start(4);
        CSharpFile.Line("text");

        try
        {
            CSharpFile.Replace(null, "x");
        }
        catch(ArgumentNullException ex)
        {
            nullToken = ex;
        }

        try
        {
            CSharpFile.Replace(string.Empty, "y");
        }
        catch(ArgumentException ex)
        {
            emptyToken = ex;
        }

        Assert.NotNull(nullToken);
        Assert.Equal("oldValue", nullToken.ParamName);
        Assert.NotNull(emptyToken);
        Assert.Equal("oldValue", emptyToken.ParamName);
        Assert.StartsWith("The text to replace cannot be empty.", emptyToken.Message, StringComparison.Ordinal);
        Assert.Equal(ExpectedText.Lines("text;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A file much bigger than the buffer the writer starts with is written whole, and a replacement in it gives the same text
    /// as a replacement in the plain text.
    /// </summary>
    [Fact]
    public void ALongFileGrowsTheBufferAndStillReplacesCorrectly()
    {
        var plain = new StringBuilder();

        CSharpFile.Start(4);

        for(var i = 0; i < 20000; i++)
        {
            var number = i.ToString(CultureInfo.InvariantCulture);

            CSharpFile.Line("value" + number + " = 1");
            plain.Append("value").Append(number).Append(" = 1;").Append(ExpectedText.NewLine);
        }

        var written = CSharpFile.ToString();

        Assert.True(written.Length > 100000);
        Assert.Equal(plain.ToString(), written);

        CSharpFile.Replace("value1", "v");
        CSharpFile.Replace(" = 1;", " = 22222;");

        var replaced = plain.ToString().Replace("value1", "v").Replace(" = 1;", " = 22222;");

        Assert.Equal(replaced, CSharpFile.ToString());
    }
}