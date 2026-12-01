using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of a documentation comment that sits below the attributes, on the text of a pass of the fix.
/// </summary>
public sealed class DocBelowAttributeFormTests
{
    private static WriterTrial Try(string text)
    {
        return WriterTrial.Run(text, ForbidKind("T-A", "doc-below-attribute"));
    }

    /// <summary>
    /// The comment moves above the attribute, its lines unchanged.
    /// </summary>
    [Fact]
    public void TheCommentMovesAboveTheAttributeWithItsLinesUnchanged()
    {
        var text = Lines("class A", "{", "    [Obsolete]", "    /// <summary>The first line", "    /// and the second.</summary>", "    int M()", "    {", "        return 1;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>The first line", "    /// and the second.</summary>", "    [Obsolete]", "    int M()", "    {", "        return 1;", "    }", "}");

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Equal(1, trial.Written);
        Assert.Empty(trial.Reasons);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// A file indented with tabs and ended with carriage returns gets both, and the comment goes above the first of two attributes.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(Lines("class A", "{", "    [A]", "    [B]", "    /// <summary>The count.</summary>", "    int x;", "}")));
        var expected = WithCrLf(WithTabs(Lines("class A", "{", "    /// <summary>The count.</summary>", "    [A]", "    [B]", "    int x;", "}")));

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// A comment written between slash-star-star and star-slash, a plain comment between the attribute and the documentation,
    /// and a documentation comment that already stands above the attributes are left as they are, and the reason is said.
    /// </summary>
    /// <param name="member">The member the class holds, as it is written.</param>
    /// <param name="reason">The reason the fix gives.</param>
    [Theory]
    [InlineData("    [A]\n    /** The count. */\n    int x;", "the documentation comment is written between /** and */")]
    [InlineData("    [A]\n    // a note\n    /// <summary>The count.</summary>\n    int x;", "something other than white space sits between the documentation comment and the attributes")]
    [InlineData("    /// <summary>The kind.</summary>\n    [A]\n    /// <summary>The count.</summary>\n    int x;", "a documentation comment already stands above the attributes")]
    [InlineData("    [A(/* in */ 1)]\n    /// <summary>The count.</summary>\n    int x;", "something other than white space sits between the documentation comment and the attributes")]
    public void ACommentThatCannotMoveIsLeftAlone(string member, string reason)
    {
        var text = Lines("class A", "{", member, "}");

        var trial = Try(text);

        Assert.Equal(text, trial.Text);
        Assert.Equal(reason, trial.Reasons[0]);
    }

    /// <summary>
    /// One rule after the other on the same declaration: the attribute alone on its line, and then the comment above it.
    /// </summary>
    [Fact]
    public void TheInlineAttributeRuleAndTheDocumentationRuleWorkOnTheSameDeclaration()
    {
        var text = Lines("class A", "{", "    [A]", "    /// <summary>The count.</summary>", "    [B] int x;", "}");
        var expected = Lines("class A", "{", "    /// <summary>The count.</summary>", "    [A]", "    [B]", "    int x;", "}");

        var first = WriterTrial.Run(text, ForbidKind("T-A", "inline-attribute"));
        var second = WriterTrial.Run(first.Text, ForbidKind("T-B", "doc-below-attribute"));

        Assert.Equal(expected, second.Text);
        Assert.Null(first.ProofReason);
        Assert.Null(second.ProofReason);
    }
}