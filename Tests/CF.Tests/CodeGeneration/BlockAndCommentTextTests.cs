using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for blocks (Blocks.cs) and for comments and regions (Comments.cs).
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class BlockAndCommentTextTests
{
    /// <summary>
    /// A block opens with a brace and indents what follows; closing it goes back and writes the brace.
    /// </summary>
    [Fact]
    public void ABlockIndentsWhatFollowsUntilItIsClosed()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenBlock();
        CSharpFile.Line("inside = 1");
        CSharpFile.CloseBlock();
        CSharpFile.Line("outside = 2");

        var expected = ExpectedText.Lines("{", "    inside = 1;", "}", "outside = 2;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A block can be closed with a parenthesis and a semicolon, with a semicolon, with a comma or with any text.
    /// </summary>
    [Fact]
    public void ABlockCanBeClosedWithAParenthesisASemicolonACommaOrAnyText()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenBlock();
        CSharpFile.OpenBlock();
        CSharpFile.Line("a");
        CSharpFile.CloseBlockWithParenthesis();
        CSharpFile.OpenBlock();
        CSharpFile.Line("b");
        CSharpFile.CloseBlockWithSemicolon();
        CSharpFile.OpenBlock();
        CSharpFile.Line("c");
        CSharpFile.CloseBlockWithComma();
        CSharpFile.OpenBlock();
        CSharpFile.Line("d");
        CSharpFile.CloseBlock("} // end of d");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "{",
            "    {",
            "        a;",
            "    });",
            "    {",
            "        b;",
            "    };",
            "    {",
            "        c;",
            "    },",
            "    {",
            "        d;",
            "    } // end of d",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A comment is two slashes, a space and the text, at the current indentation; an empty comment keeps the space.
    /// </summary>
    [Fact]
    public void ACommentIsTwoSlashesAndTheText()
    {
        CSharpFile.Start(4);
        CSharpFile.Comment("a plain note");
        CSharpFile.Indent();
        CSharpFile.Comment("an indented note");
        CSharpFile.Comment((string)null);

        var expected = ExpectedText.Lines("// a plain note", "    // an indented note", "    // ");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A block comment writes its lines one level deeper between the opening and the closing marks, which are at the
    /// indentation it was opened at; a comment without lines is the two marks.
    /// </summary>
    [Fact]
    public void ABlockCommentWritesItsLinesOneLevelDeeper()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Comment(new List<string> { "first line", "second line" });
        CSharpFile.Comment(new List<string>());

        var expected = ExpectedText.Lines(
            "    /*",
            "        first line",
            "        second line",
            "    */",
            "    /*",
            "    */");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A region is a directive with a name at the current indentation, closed by an end directive at the indentation it is
    /// written at.
    /// </summary>
    [Fact]
    public void ARegionIsWrittenAtTheCurrentIndentation()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.OpenRegion("Helpers And Such");
        CSharpFile.Line("helper()");
        CSharpFile.CloseRegion();

        var expected = ExpectedText.Lines("    #region Helpers And Such", "    helper();", "    #endregion");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}