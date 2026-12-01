using CF.Core.Fixes;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NameRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of a member reached through this, fixed through the whole run.
/// </summary>
public sealed class ThisAccessFormTests
{
    private static FixedCode Try(string text)
    {
        return Fix(text, ForbidThisAccess("T-A"));
    }

    /// <summary>
    /// A field, a property and a method called through this are each written without it, and nothing else changes.
    /// </summary>
    [Fact]
    public void AFieldAPropertyAndAMethodAreWrittenWithoutThis()
    {
        var text = Lines("class A", "{", "    private int _field;", "    public int Prop { get; set; }", "    private void Run()", "    {", "    }", "    public void M()", "    {", "        this._field = 1;", "        this.Prop = 2;", "        this.Run();", "    }", "}");
        var expected = Lines("class A", "{", "    private int _field;", "    public int Prop { get; set; }", "    private void Run()", "    {", "    }", "    public void M()", "    {", "        _field = 1;", "        Prop = 2;", "        Run();", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 10, 11, 12 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A field that is not hidden by the parameter beside it is written without this, and the field the parameter hides is not:
    /// the name alone would mean the parameter there, and the reason says so.
    /// </summary>
    [Fact]
    public void AFieldTheParameterDoesNotHideIsWrittenWithoutThisAndTheOneItHidesIsNot()
    {
        var text = Lines("class A", "{", "    private int _count;", "    private int count;", "    public A(int count)", "    {", "        this._count = count;", "        this.count = count;", "    }", "}");
        var expected = Lines("class A", "{", "    private int _count;", "    private int count;", "    public A(int count)", "    {", "        _count = count;", "        this.count = count;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 7 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(8, fixedCode.NotFixed[0].Line);
        Assert.Equal(9, fixedCode.NotFixed[0].Column);
        Assert.Equal("`count` alone would mean the parameter, not the member", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A local that hides the member is named by its kind in the reason.
    /// </summary>
    [Fact]
    public void ALocalThatHidesTheMemberIsNamedInTheReason()
    {
        var text = Lines("class A", "{", "    private int count;", "    public void M()", "    {", "        var count = 1;", "        this.count = count;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`count` alone would mean the local, not the member", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A member that is declared nowhere in the file does not resolve, so the place is left alone with the reason.
    /// </summary>
    [Fact]
    public void AMemberDeclaredNowhereInTheFileIsLeftAlone()
    {
        var text = Lines("class A", "{", "    public void M()", "    {", "        this.Missing();", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`Missing` cannot be resolved in this file alone", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// An extension method called on this cannot be called without it, so the place is left alone with the reason.
    /// </summary>
    [Fact]
    public void AnExtensionMethodCalledOnThisIsLeftAlone()
    {
        var text = Lines("class A", "{", "    public int M()", "    {", "        return this.Twice();", "    }", "}", "static class Extensions", "{", "    public static int Twice(this A a)", "    {", "        return 2;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`Twice` is an extension method and needs `this`", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// An element access on this and this passed as an argument are not a member reached through this: nothing is reported
    /// and nothing changes.
    /// </summary>
    [Fact]
    public void AnElementAccessAndThisPassedAsAnArgumentAreUntouched()
    {
        var text = Lines("class A", "{", "    public int this[int i]", "    {", "        get { return i; }", "    }", "    private static void F(A a)", "    {", "    }", "    public void M()", "    {", "        var a = this[0];", "        F(this);", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A comment between this, the dot and the name is not dropped: the place is left alone with the reason.
    /// </summary>
    [Fact]
    public void ACommentInsideTheAccessLeavesThePlaceAlone()
    {
        var text = Lines("class A", "{", "    private int _a;", "    public void M()", "    {", "        this /* the field */ ._a = 1;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a comment sits between `this`, the `.` and the name", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A file with carriage returns and tabs keeps every other byte, a line break between this and the name included.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsAndTabsKeepsEveryOtherByte()
    {
        var text = WithCrLf(WithTabs(Lines("class A", "{", "    private int _a;", "    public int M()", "    {", "        this._a = 1;", "        return this", "            ._a;", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("class A", "{", "    private int _a;", "    public int M()", "    {", "        _a = 1;", "        return _a;", "    }", "}")));

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>Overloads reached without this still bind to the same methods when called with the same arguments.</summary>
    [Fact]
    public void AnOverloadedCallIsWrittenWithoutThisWhenTheSameOverloadWins()
    {
        var declarations = Lines("class A", "{", "    private void Foo() { }", "    private void Foo(int value) { }");
        var text = declarations + Lines("    public void M() { this.Foo(); this.Foo(1); }", "}");
        var expected = declarations + Lines("    public void M() { Foo(); Foo(1); }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(2, fixedCode.Fixed.Count);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>The receiver keeps the instance call when a static local function or a delegate parameter would be called.</summary>
    [Fact]
    public void ACallKeepsThisWhenThePlainNameWouldCallSomethingElse()
    {
        var text = Lines(
            "class A",
            "{",
            "    private void Foo(long value) { }",
            "    public void M()",
            "    {",
            "        static void Foo(int value) { }",
            "        this.Foo(1);",
            "    }",
            "    public void N(System.Action<int> Foo) { this.Foo(1); }",
            "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(2, fixedCode.NotFixed.Count);
        Assert.Equal("`Foo` alone would mean the local function, not the member", fixedCode.NotFixed[0].Reason);
        Assert.Equal("`Foo` alone would mean the parameter, not the member", fixedCode.NotFixed[1].Reason);
    }

    /// <summary>The call made through a property keeps its receiver if the same name would resolve to the type instead.</summary>
    [Fact]
    public void APropertyKeepsThisWhenItsNameWouldPickAStaticCall()
    {
        var declarations = Lines(
            "class Color { public static int Pick() { return 1; } }",
            "static class ColorExtensions { public static int Pick(this Color value) { return 2; } }",
            "class A",
            "{",
            "    private int _other;",
            "    public Color Color { get; } = new Color();");
        var text = declarations + Lines("    public int M() { this._other = 1; return this.Color.Pick(); }", "}");
        var expected = declarations + Lines("    public int M() { _other = 1; return this.Color.Pick(); }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Single(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`Color` alone would not mean the member here", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>An escaped member keeps the at sign when it is written without this.</summary>
    [Fact]
    public void AnEscapedMemberNameIsWrittenWithoutThis()
    {
        var text = Lines("class A", "{", "    private int @event;", "    public int M() { return this.@event; }", "}");
        var expected = Lines("class A", "{", "    private int @event;", "    public int M() { return @event; }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Single(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }
}