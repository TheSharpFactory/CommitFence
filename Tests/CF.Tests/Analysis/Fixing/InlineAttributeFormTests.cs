using CF.Core.Fixes;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of an attribute that shares its line with what follows it, fixed through the whole run.
/// </summary>
public sealed class InlineAttributeFormTests
{
    private static FixedCode Try(string text)
    {
        return Fix(text, ForbidKind("T-A", "inline-attribute"));
    }

    /// <summary>
    /// What follows the attribute goes to the next line, with the indentation of the attribute.
    /// </summary>
    [Fact]
    public void WhatFollowsTheAttributeGoesToTheNextLine()
    {
        var text = Lines("class A", "{", "    [Obsolete] int M()", "    {", "        return 1;", "    }", "}");
        var expected = Lines("class A", "{", "    [Obsolete]", "    int M()", "    {", "        return 1;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// The attribute of a type is moved the same way, and a file indented with tabs and ended with carriage returns gets both.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsAndEndedWithCarriageReturnsGetsBoth()
    {
        var text = WithCrLf(WithTabs(Lines("namespace N", "{", "    [Serializable] public class A", "    {", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("namespace N", "{", "    [Serializable]", "    public class A", "    {", "    }", "}")));

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// Each attribute list of a member is moved when it is its turn: the first, and then the second in the next pass, when it
    /// starts its line.
    /// </summary>
    [Fact]
    public void AnAttributeThatDoesNotStartItsLineIsMovedInTheNextPass()
    {
        var text = Lines("class A", "{", "    [A] [B] int x;", "}");
        var expected = Lines("class A", "{", "    [A]", "    [B]", "    int x;", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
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

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }
}