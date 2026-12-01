using System;
using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The guard beside a directive: a change that puts line endings in the place of as many line endings is let through, and
/// every other change beside a directive is refused.
/// </summary>
public sealed class DirectiveGuardTests
{
    private static string WithRegion { get; } = "class A\n{\n#region Members\n    int x;\n#endregion\n}\n";

    private static FixWalk WalkOf(string text)
    {
        var input = new FixInput
        {
            Text = text,
            FilePath = SamplePath,
            Rule = LineEndings("T-A", "lf"),
            LinesToLeaveAlone = new List<int>(),
            ActiveRules = new List<RuleDefinition>(),
            Writers = ProductWriters.Catalog
        };

        return FixWalker.Walk(text, SourceCodeKind.Regular, input);
    }

    // The position of the line ending that follows the opening brace.
    private static int EndingAfterBrace(string text)
    {
        return text.AsSpan().IndexOf('{') + 1;
    }

    private static bool IsBeside(string text, int start, int length, string newText)
    {
        var edits = new List<TextEdit>
        {
            new TextEdit(start, length, newText)
        };

        return DirectiveGuard.IsBeside(WalkOf(text), edits);
    }

    /// <summary>
    /// A line ending written as the other line ending beside a region line is let through.
    /// </summary>
    [Fact]
    public void ALineEndingWrittenAsAnotherLineEndingIsLetThrough()
    {
        var at = EndingAfterBrace(WithRegion);

        Assert.False(IsBeside(WithRegion, at, 1, "\r\n"));
    }

    /// <summary>
    /// Two line endings written as two line endings in one change are let through too.
    /// </summary>
    [Fact]
    public void TwoLineEndingsWrittenAsTwoLineEndingsAreLetThrough()
    {
        var text = "class A\n{\n\n#region Members\n    int x;\n#endregion\n}\n";
        var at = EndingAfterBrace(text);

        Assert.False(IsBeside(text, at, 2, "\r\n\r\n"));
    }

    /// <summary>
    /// A line ending written as two line endings, or as nothing, or as other text, beside a region line is still refused.
    /// </summary>
    /// <param name="newText">What replaces the line ending.</param>
    [Theory]
    [InlineData("\n\n")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\n ")]
    public void AnyOtherChangeOfALineEndingBesideADirectiveIsRefused(string newText)
    {
        var at = EndingAfterBrace(WithRegion);

        Assert.True(IsBeside(WithRegion, at, 1, newText));
    }

    /// <summary>
    /// A line ending put where there was none, beside a region line, is still refused.
    /// </summary>
    [Fact]
    public void ALineEndingAddedBesideADirectiveIsRefused()
    {
        var at = EndingAfterBrace(WithRegion);

        Assert.True(IsBeside(WithRegion, at, 0, "\n"));
    }

    /// <summary>
    /// A line ending and the character before it written as a line ending, beside a region line, is still refused: more than
    /// line endings stand in the old text.
    /// </summary>
    [Fact]
    public void AChangeOfALineEndingAndOfTextBesideADirectiveIsRefused()
    {
        var at = EndingAfterBrace(WithRegion);

        Assert.True(IsBeside(WithRegion, at - 1, 2, "\n"));
    }
}