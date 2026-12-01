using CF.Core.Fixes;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NameRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A place a writer gets wrong no longer takes the file with it: the writers of the product, run on a file with one place they
/// cannot write well and one they can, fix the second and leave the first as it was, with a reason. Whatever the reason says is
/// not looked at here: it comes from the proof or from the writer, and either way the place is left alone.
/// </summary>
public sealed class OtherPlacesAreFixedTests
{
    private static void AssertOnlyThePlaceAtIsLeftAlone(FixedCode fixedCode, string expected, int line)
    {
        Assert.Equal(expected, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(line, fixedCode.NotFixed[0].Line);
        Assert.NotEmpty(fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A System.IntPtr beside a type named nint is left alone, and the one in the other namespace is written as nint.
    /// </summary>
    [Fact]
    public void AnIntPtrThatNintWouldReplaceByAnotherTypeIsLeftAloneAndTheOtherIsFixed()
    {
        var text = Lines("using System;", "namespace N1", "{", "    class nint { }", "    class A { System.IntPtr p; }", "}", "namespace N2", "{", "    class B { System.IntPtr q; }", "}");
        var expected = Lines("using System;", "namespace N1", "{", "    class nint { }", "    class A { System.IntPtr p; }", "}", "namespace N2", "{", "    class B { nint q; }", "}");
        var rule = Forbidding("T-A", "usage", Conditions(Condition("writtenName", Comparison.Is, Text("IntPtr"))));

        var fixedCode = Fix(text, rule);

        Assert.Equal(new int[] { 9 }, fixedCode.Fixed);
        AssertOnlyThePlaceAtIsLeftAlone(fixedCode, expected, 5);
    }

    /// <summary>
    /// A string whose keyword String would stand for a field is left alone, and the other places of the file are fixed.
    /// </summary>
    [Fact]
    public void AStringThatAFieldNamedStringWouldShadowIsLeftAloneAndTheOthersAreFixed()
    {
        var text = Lines("using System;", "class A", "{", "    private int String;", "    string M(string s)", "    {", "        return string.Empty;", "    }", "}");
        var expected = Lines("using System;", "class A", "{", "    private Int32 String;", "    String M(String s)", "    {", "        return string.Empty;", "    }", "}");

        var fixedCode = Fix(text, ForbidKeywords("T-A"));

        Assert.Equal(new int[] { 4, 5, 5 }, fixedCode.Fixed);
        AssertOnlyThePlaceAtIsLeftAlone(fixedCode, expected, 7);
    }

    /// <summary>
    /// A this that the type of the same name as the property would take over is left alone, and the other this is taken away.
    /// </summary>
    [Fact]
    public void AThisThatTheTypeOfTheSameNameWouldTakeOverIsLeftAloneAndTheOtherIsFixed()
    {
        var text = Lines(
            "class Color",
            "{",
            "    public static int Pick() { return 1; }",
            "}",
            "static class ColorExt",
            "{",
            "    public static int Pick(this Color c) { return 2; }",
            "}",
            "class Box",
            "{",
            "    private int _other;",
            "    public Color Color { get; } = new Color();",
            "    public int M()",
            "    {",
            "        this._other = 1;",
            "        return this.Color.Pick();",
            "    }",
            "}");
        var expected = text.Replace("this._other = 1;", "_other = 1;");

        var fixedCode = Fix(text, ForbidThisAccess("T-A"));

        Assert.Equal(new int[] { 15 }, fixedCode.Fixed);
        AssertOnlyThePlaceAtIsLeftAlone(fixedCode, expected, 16);
    }

    /// <summary>
    /// A loop whose body already uses the word nint is left alone when the counter is asked to be nint, and the other loop is
    /// renamed.
    /// </summary>
    [Fact]
    public void ALoopWhoseBodyUsesNintIsLeftAloneAndTheOtherLoopIsRenamed()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        for(var idx = 0; idx < 3; idx++)", "        {", "            var m = nint.MaxValue;", "        }", "        for(var idx = 0; idx < 3; idx++)", "        {", "            var y = idx;", "        }", "    }", "}");
        var expected = Lines("class A", "{", "    void M()", "    {", "        for(var idx = 0; idx < 3; idx++)", "        {", "            var m = nint.MaxValue;", "        }", "        for(var nint = 0; nint < 3; nint++)", "        {", "            var y = nint;", "        }", "    }", "}");

        var fixedCode = Fix(text, LoopCounterIs("T-A", "nint"));

        Assert.Equal(new int[] { 9 }, fixedCode.Fixed);
        AssertOnlyThePlaceAtIsLeftAlone(fixedCode, expected, 5);
    }
}