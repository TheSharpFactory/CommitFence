using System;
using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DocumentationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The proof of the comments knows the lines a writer declares it adds: the comments of the fixed text, with exactly those lines
/// taken out, are the comments of the original. Each wrong write is a writer written for the test.
/// </summary>
public sealed class CommentProofTests
{
    private static string TextWithOneUndocumentedMethod { get; } = Lines("class A", "{", "    void M()", "    {", "    }", "}");

    private static FixedCode Fixed(string text, string inserted, string[] declared, string oldWord)
    {
        var writer = new CommentLinesWriter(inserted, declared, oldWord, oldWord == null ? null : "new");

        return Fix(FileOf(text), Present("method"), Catalog(writer));
    }

    private static void AssertStopped(FixedCode fixedCode, string text, string reason)
    {
        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.Changes);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A writer that declares the two lines it adds is let through: the lines taken out leave the comments the text had.
    /// </summary>
    [Fact]
    public void AWriterThatDeclaresTheLinesItAddsIsLetThrough()
    {
        var fixedCode = Fixed(TextWithOneUndocumentedMethod, "/// one\n    /// two\n    ", new string[] { "/// one", "/// two" }, null);

        Assert.Equal(Lines("class A", "{", "    /// one", "    /// two", "    void M()", "    {", "    }", "}"), fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A writer that declares one line and adds two is stopped: the second line was not declared.
    /// </summary>
    [Fact]
    public void AWriterThatDeclaresOneLineAndAddsTwoIsStopped()
    {
        var fixedCode = Fixed(TextWithOneUndocumentedMethod, "/// one\n    /// two\n    ", new string[] { "/// one" }, null);

        AssertStopped(fixedCode, TextWithOneUndocumentedMethod, "the fix did not keep the code as it was: the fixed text has the comment `/// one     /// two ` that was not there");
    }

    /// <summary>
    /// A writer that adds the line it declares and changes a word of a comment that was there is stopped.
    /// </summary>
    [Fact]
    public void AWriterThatAddsTheDeclaredLineAndChangesAWordOfTheCommentThatWasThereIsStopped()
    {
        var text = Lines("class A", "{", "    /// <summary>The old word.</summary>", "    int First()", "    {", "        return 0;", "    }", "", "    void M()", "    {", "    }", "}");

        var fixedCode = Fixed(text, "/// one\n    ", new string[] { "/// one" }, "old");

        AssertStopped(fixedCode, text, "the fix did not keep the code as it was: the comment `/// <summary>The old word.</summary> ` was changed or moved");
    }

    /// <summary>
    /// A writer that declares a line and adds none is stopped: the declared line is nowhere in the fixed text.
    /// </summary>
    [Fact]
    public void AWriterThatDeclaresALineAndAddsNoneIsStopped()
    {
        var fixedCode = Fixed(TextWithOneUndocumentedMethod, " ", new string[] { "/// one" }, null);

        AssertStopped(fixedCode, TextWithOneUndocumentedMethod, "the fix did not keep the code as it was: a line of comment a writer declared was not found: `/// one`");
    }

    private static ArgumentException ArgumentRefusal(string text, List<int> kept)
    {
        var tree = FixParsing.Parse(text, SourceCodeKind.Regular);

        try
        {
            CommentProof.Check(tree, tree, new List<string>(), kept);
        }
        catch(ArgumentException refused)
        {
            return refused;
        }

        return null;
    }

    /// <summary>
    /// A mapping of the kept tokens that does not have one entry for each token of the original text is refused loudly: the
    /// check that a comment stayed between the same tokens is never skipped.
    /// </summary>
    [Fact]
    public void AMappingOfTheWrongSizeIsRefused()
    {
        var kept = new List<int> { 0, 1, 2 };

        var refused = ArgumentRefusal(TextWithOneUndocumentedMethod, kept);

        Assert.NotNull(refused);
        Assert.Equal("kept", refused.ParamName);
        Assert.StartsWith("The mapping of the kept tokens has 3 entries; the original text has 11 tokens.", refused.Message);
    }
}