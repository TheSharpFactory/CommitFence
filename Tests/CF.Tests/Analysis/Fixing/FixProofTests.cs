using CF.Core.Fixes;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Each proof that a fixed text must pass stops a wrong write, here by a writer written for the test.
/// </summary>
public sealed class FixProofTests
{
    private static string Wrote(params string[] statements)
    {
        return InMethod(statements);
    }

    private static void AssertEveryPlaceIsNotFixedBecause(FixedCode fixedCode, string text, string reason)
    {
        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.Changes);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The first proof: a write that leaves a text that does not parse is stopped, and the original comes back.
    /// </summary>
    [Fact]
    public void AWriteThatLeavesATextThatDoesNotParseIsStopped()
    {
        var text = Wrote("        var y = x + 1;", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new BreakingSyntaxWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the fixed text does not parse");

        Assert.Equal(6, fixedCode.NotFixed[0].Line);
    }

    /// <summary>
    /// The second proof: a write that changes a token it did not declare is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatChangesATokenItDidNotDeclareIsStopped()
    {
        var text = Wrote("        var y = x + 1;", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new RenamingWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the token `y` at line 6 became `yRenamed`");
    }

    /// <summary>
    /// The second proof also keeps every comment: a write that drops one is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatDropsACommentIsStopped()
    {
        var text = Wrote("        var y = x + 1;", "        // the result", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new CommentDroppingWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the comment `// the result` is gone");
    }

    /// <summary>
    /// The third proof: a write that gives the place a value other than the one asked is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatGivesAValueOtherThanTheOneAskedIsStopped()
    {
        var text = Wrote("        var y = x + 1;", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new WrongValueWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the place at line 6 has blankLineBefore false, not true as asked");
    }

    /// <summary>
    /// The fourth proof: a write that gives an else to another if is stopped, though every other proof passes.
    /// </summary>
    [Fact]
    public void AWriteThatGivesAnElseToAnotherIfIsStopped()
    {
        var text = Wrote("        if (a)", "        {", "            while (b)", "                if (c)", "                    F();", "        }", "        else", "            G();");

        var fixedCode = Fix(FileOf(text), IfBraces("T-A", false), Catalog(new BlindBraceRemover()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: an else of the if at line 5 belongs to another if");
    }

    /// <summary>
    /// The same text, with the writers of the product, is stopped before any write: the else would change owner.
    /// </summary>
    [Fact]
    public void TheWriterOfTheProductDoesNotWriteWhereTheElseWouldChangeOwner()
    {
        var text = Wrote("        if (a)", "        {", "            while (b)", "                if (c)", "                    F();", "        }", "        else", "            G();");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the braces cannot be taken away here: an else that follows would belong to the if inside");
    }

    /// <summary>
    /// The third proof, for a construct a plain form removes: a plain form that changes nothing but white space leaves the
    /// construct where it was, and is stopped.
    /// </summary>
    [Fact]
    public void APlainFormThatLeavesTheConstructInPlaceIsStopped()
    {
        var text = InMethod("        const int a = 1, b = 2;");
        var catalog = CatalogOf(Writers(), PlainForms(new WhiteSpacePlainForm("multiple-variables")));

        var fixedCode = Fix(FileOf(text), ForbidKind("T-A", "multiple-variables"), catalog);

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the place at line 5 still breaks the rule after the fix");
    }

    /// <summary>
    /// The second proof still compares the characters of a comment: a write that changes one is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatChangesACharacterOfACommentIsStopped()
    {
        var text = Wrote("        var y = x + 1;", "        // the result", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new CommentEditingWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the comment `// the result` was changed or moved");
    }

    /// <summary>
    /// The same holds for a comment over several lines in a file that ends its lines with carriage returns and line feeds: its
    /// line endings count as one with the others, its other characters do not.
    /// </summary>
    [Fact]
    public void AWriteThatChangesACharacterOfACommentOverSeveralLinesIsStopped()
    {
        var text = WithCrLf(Wrote("        var y = x + 1;", "        /* the first", "           and the second */", "        return y;"));

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new CommentEditingWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Contains("the comment", fixedCode.NotFixed[0].Reason);
        Assert.Contains("was changed or moved", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A line ending inside a token is part of the token's text: a write that changes the line ending of a string that spans
    /// lines is stopped by the second proof.
    /// </summary>
    [Fact]
    public void AWriteThatChangesTheLineEndingInsideAStringIsStopped()
    {
        var text = WithCrLf(Wrote("        var s = @\"one", "two\";", "        return 1;"));

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new StringEndingWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.StartsWith("the fix did not keep the code as it was: the token", fixedCode.NotFixed[0].Reason);
        Assert.Contains("at line 5", fixedCode.NotFixed[0].Reason);
    }
}