using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of an attribute that shares its line with what follows it, on the text of a pass of the fix.
/// </summary>
public sealed class InlineAttributeFormTests
{
    private static WriterTrial Try(string text)
    {
        return WriterTrial.Run(text, ForbidKind("T-A", "inline-attribute"));
    }

    /// <summary>
    /// What follows the attribute goes to the next line, with the indentation of the attribute.
    /// </summary>
    [Fact]
    public void WhatFollowsTheAttributeGoesToTheNextLine()
    {
        var text = Lines("class A", "{", "    [Obsolete] int M()", "    {", "        return 1;", "    }", "}");
        var expected = Lines("class A", "{", "    [Obsolete]", "    int M()", "    {", "        return 1;", "    }", "}");

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Equal(1, trial.Written);
        Assert.Empty(trial.Reasons);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// The attribute of a type is moved the same way, and a file indented with tabs and ended with carriage returns gets both.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(Lines("namespace N", "{", "    [Serializable] public class A", "    {", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("namespace N", "{", "    [Serializable]", "    public class A", "    {", "    }", "}")));

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Null(trial.ProofReason);
    }

    /// <summary>
    /// Each attribute list of a member is moved when it is its turn: the first, and then the second when it starts its line.
    /// </summary>
    [Fact]
    public void OnlyAnAttributeThatStartsItsLineIsMoved()
    {
        var text = Lines("class A", "{", "    [A] [B] int x;", "}");
        var expected = Lines("class A", "{", "    [A]", "    [B] int x;", "}");

        var trial = Try(text);

        Assert.Equal(expected, trial.Text);
        Assert.Equal("the attribute does not start its line", trial.Reasons[0]);
    }

    /// <summary>
    /// An attribute of an accessor, of a return value, or followed by a comment is left as it is, and the reason is said.
    /// </summary>
    /// <param name="member">The member the class holds, as it is written.</param>
    /// <param name="reason">The reason the fix gives.</param>
    [Theory]
    [InlineData("    int P { [A] get; }", "the attribute is on an accessor, a parameter, a type parameter or a return value, not on a type or a member")]
    [InlineData("    [return: A] int M() { return 1; }", "the attribute is on an accessor, a parameter, a type parameter or a return value, not on a type or a member")]
    [InlineData("    [A] /* the field */ int x;", "a comment sits between the attribute and what follows it")]
    public void AnAttributeThatCannotBeMovedIsLeftAlone(string member, string reason)
    {
        var text = Lines("class A", "{", member, "}");

        var trial = Try(text);

        Assert.Equal(text, trial.Text);
        Assert.Equal(reason, trial.Reasons[0]);
    }
}