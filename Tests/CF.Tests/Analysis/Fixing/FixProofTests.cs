using System.Collections.Generic;
using System.Globalization;
using CF.Analysis.Fixing;
using CF.Core.Fixes;
using CF.Core.Rules;
using CF.Tests.CodeGeneration;
using Microsoft.CodeAnalysis;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Each proof that a fixed text must pass stops a wrong write, here by a writer written for the test.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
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

    /// <summary>
    /// The second proof lines the tokens up exactly where a text is declared both added and removed: protected internal written as
    /// private protected removes and adds the word protected, and the text is let through.
    /// </summary>
    [Fact]
    public void ATokenDeclaredBothAddedAndRemovedIsLetThrough()
    {
        var text = Lines("class A", "{", "    protected internal int _x;", "}");
        var rule = Requiring("T-A", "field", NoConditions, Conditions(Condition("writtenAccess", Comparison.Is, Text("private protected"))));

        var fixedCode = Fix(text, rule);

        Assert.Equal(Lines("class A", "{", "    private protected int _x;", "}"), fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    private static string CommentsReason(string before, string after)
    {
        var original = FixParsing.Parse(before, SourceCodeKind.Regular);
        var changed = FixParsing.Parse(after, SourceCodeKind.Regular);
        var kept = new List<int>();

        foreach(var token in original.GetRoot().DescendantTokens())
        {
            kept.Add(kept.Count);
        }

        return CommentProof.Check(original, changed, new List<string>(), kept);
    }

    /// <summary>
    /// The second proof keeps the comment that sits on the line of a directive: one that is changed, and one that is dropped,
    /// are both stopped.
    /// </summary>
    [Fact]
    public void AChangedOrDroppedCommentOnTheLineOfADirectiveIsStopped()
    {
        var text = Lines("class A", "{", "#pragma warning disable CS0168 // keep this", "    int x;", "}");

        var changed = CommentsReason(text, text.Replace("// keep this", "// CHANGED"));
        var dropped = CommentsReason(text, text.Replace(" // keep this", string.Empty));

        Assert.Equal("the fix did not keep the code as it was: the comment `// keep this` was changed or moved", changed);
        Assert.Equal("the fix did not keep the code as it was: the comment `// keep this` is gone", dropped);
    }

    /// <summary>
    /// The second proof keeps each comment between the tokens it stood between: a write that moves the comment above one
    /// statement to the line below another, keeping its characters, is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatMovesACommentToAnotherStatementIsStopped()
    {
        var text = Wrote("        // step 1", "        var y = x + 1;", "        return y;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new CommentMovingWriter()));

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the comment `// step 1` was changed or moved");
    }

    /// <summary>
    /// The third proof counts the places that came from one place: a write that splits the declaration of three variables into
    /// one of one and one of two, under a rule that asks for one, leaves a place that breaks the rule inside the part it wrote,
    /// and is stopped.
    /// </summary>
    [Fact]
    public void AWriteThatLeavesANewBrokenPlaceInsideWhatItWroteIsStopped()
    {
        var text = Lines("class A", "{", "    int a, b, c;", "}");
        var catalog = CatalogOf(Writers(new PartialFieldSplitWriter()), PlainForms());

        var fixedCode = Fix(FileOf(text), Variables("T-A", Comparison.Is, 1), catalog);

        AssertEveryPlaceIsNotFixedBecause(fixedCode, text, "the fix did not keep the code as it was: the rule reports a place at line 4 that it did not report before");
    }

    /// <summary>
    /// A place that waited when the run stopped on a proof gets the reason of the proof, not a count of passes that never ran.
    /// </summary>
    [Fact]
    public void APlaceThatWaitedWhenAProofFailedGetsTheReasonOfTheProof()
    {
        var text = Wrote("        if (a)", "            if (b)", "                F();");

        var fixedCode = Fix(FileOf(text), IfBraces("T-A", true), Catalog(new UnclosedBraceWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(2, fixedCode.NotFixed.Count);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal(6, fixedCode.NotFixed[1].Line);
        Assert.Equal("the fix did not keep the code as it was: the fixed text does not parse", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the fix did not keep the code as it was: the fixed text does not parse", fixedCode.NotFixed[1].Reason);
    }

    private static string ThreeReturns()
    {
        return Wrote("        var p = 1;", "        return p;", "        var q = 2;", "        return q;", "        var r = 3;", "        return r;");
    }

    /// <summary>
    /// A place whose write fails a proof is left alone with the reason of the proof, and the places before and after it are
    /// fixed and proven together.
    /// </summary>
    [Fact]
    public void APlaceWhoseWriteFailsAProofIsLeftAloneAndTheOthersAreFixed()
    {
        var text = ThreeReturns();
        var expected = Wrote("        var p = 1;", string.Empty, "        return p;", "        var q = 2;", "        return q;", "        var r = 3;", string.Empty, "        return r;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new RenamingAtWriter("return q;")));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 6, 10 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(8, fixedCode.NotFixed[0].Line);
        Assert.Equal(9, fixedCode.NotFixed[0].Column);
        Assert.Equal("the fix did not keep the code as it was: the token `q` at line 8 became `qRenamed`", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// Two places whose writes fail a proof only together cannot be told apart: nothing is fixed, and each has the reason.
    /// </summary>
    [Fact]
    public void TwoPlacesWhoseWritesFailOnlyTogetherAreNotFixed()
    {
        var text = Wrote("        var p = 1;", "        return p;", "        var q = 2;", "        return q;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new CrowdedRenamingWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(2, fixedCode.NotFixed.Count);
        Assert.Equal("the fix did not keep the code as it was: the token `q` at line 8 became `qRenamed`", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the fix did not keep the code as it was: the token `q` at line 8 became `qRenamed`", fixedCode.NotFixed[1].Reason);
    }

    /// <summary>
    /// When the write of every place fails a proof, nothing is fixed and each place has the reason.
    /// </summary>
    [Fact]
    public void WhenEveryPlaceFailsItsProofNothingIsFixed()
    {
        var text = ThreeReturns();

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new RenamingWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(3, fixedCode.NotFixed.Count);

        foreach(var place in fixedCode.NotFixed)
        {
            Assert.Equal("the fix did not keep the code as it was: the token `p` at line 6 became `pRenamed`", place.Reason);
        }
    }

    /// <summary>
    /// When more places fail their proof than the search can try on their own, nothing is fixed; a place tried has the reason of
    /// the proof, and a place the search stopped before says so.
    /// </summary>
    [Fact]
    public void APlaceTheSearchStoppedBeforeSaysSo()
    {
        var lines = new List<string> { "class A", "{" };

        for(var i = 0; i < 40; i++)
        {
            lines.Add("    int M" + i.ToString(CultureInfo.InvariantCulture) + "()");
            lines.Add("    {");
            lines.Add("        var v = 1;");
            lines.Add("        return v;");
            lines.Add("    }");
        }

        lines.Add("}");

        var text = Lines(lines.ToArray());
        var proof = "the fix did not keep the code as it was: the place at line 6 has blankLineBefore false, not true as asked";
        var notTried = "the fix stopped before trying this place on its own: too many places of the file could not be fixed";

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new WrongValueWriter()));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(40, fixedCode.NotFixed.Count);
        Assert.Equal(proof, fixedCode.NotFixed[0].Reason);
        Assert.Equal(notTried, fixedCode.NotFixed[39].Reason);

        foreach(var place in fixedCode.NotFixed)
        {
            Assert.True(string.CompareOrdinal(place.Reason, proof) == 0 || string.CompareOrdinal(place.Reason, notTried) == 0, place.Reason);
        }
    }
}