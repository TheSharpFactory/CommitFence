using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NameRules;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// A change inside an expression whose text the called method receives through CallerArgumentExpression changes what the program
/// gets, so the place is left alone, whichever writer made the change; the rest of the file is fixed.
/// </summary>
public sealed class CapturedTextProofTests
{
    private static string Kept { get; } = "the expression is passed where the text of the argument is kept";

    /// <summary>
    /// this. stays inside the condition of an assertion, whose text is its message; it goes from the argument of a plain method,
    /// from a call that does not resolve, from a call of the plain method that names no method keeping a text, and from another
    /// statement.
    /// </summary>
    [Fact]
    public void ThisStaysWhereTheTextOfTheArgumentIsKeptAndGoesElsewhere()
    {
        var text = Lines("using System.Diagnostics;", "", "class A", "{", "    private int count;", "", "    private static void Use(int value)", "    {", "    }", "", "    public void M()", "    {", "        Debug.Assert(this.count > 0);", "        Use(this.count);", "        Missing.Check(this.count);", "        Use(this.count, unknown);", "        this.count = 1;", "    }", "}");
        var expected = Lines("using System.Diagnostics;", "", "class A", "{", "    private int count;", "", "    private static void Use(int value)", "    {", "    }", "", "    public void M()", "    {", "        Debug.Assert(this.count > 0);", "        Use(count);", "        Missing.Check(count);", "        Use(count, unknown);", "        count = 1;", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccess("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 14, 15, 16, 17 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal(22, fixedCode.NotFixed[0].Column);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// An assertion keeps the text of its condition only when it is given no message of its own: this. stays in the condition of
    /// the first and goes from the condition of the second.
    /// </summary>
    [Fact]
    public void AnAssertionGivenItsOwnMessageKeepsNoTextOfItsCondition()
    {
        var text = Lines("using System.Diagnostics;", "", "class A", "{", "    private int x;", "", "    public void M()", "    {", "        Debug.Assert(this.x > 0);", "        Debug.Assert(this.x > 0, \"the folder\");", "    }", "}");
        var expected = Lines("using System.Diagnostics;", "", "class A", "{", "    private int x;", "", "    public void M()", "    {", "        Debug.Assert(this.x > 0);", "        Debug.Assert(x > 0, \"the folder\");", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccess("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 10 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(9, fixedCode.NotFixed[0].Line);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A method that keeps the text of its first argument keeps no text of its second, and keeps none of its first when the call
    /// gives the parameter that keeps it an argument, by position or by name.
    /// </summary>
    [Fact]
    public void OnlyTheArgumentWhoseTextThisCallKeepsStays()
    {
        var text = Lines("using System.Runtime.CompilerServices;", "", "class A", "{", "    private int x;", "", "    private static void Check(int first, int second, [CallerArgumentExpression(nameof(first))] string text = null)", "    {", "    }", "", "    public void M()", "    {", "        Check(this.x, 1);", "        Check(1, this.x);", "        Check(this.x, 1, text: \"given\");", "        Check(this.x, 1, \"given\");", "    }", "}");
        var expected = Lines("using System.Runtime.CompilerServices;", "", "class A", "{", "    private int x;", "", "    private static void Check(int first, int second, [CallerArgumentExpression(nameof(first))] string text = null)", "    {", "    }", "", "    public void M()", "    {", "        Check(this.x, 1);", "        Check(1, x);", "        Check(x, 1, text: \"given\");", "        Check(x, 1, \"given\");", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccess("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 14, 15, 16 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comparison with null stays inside the condition of an assertion and is written with HasValue in the argument of a plain
    /// method.
    /// </summary>
    [Fact]
    public void AComparisonWithNullStaysWhereTheTextIsKeptAndIsWrittenElsewhere()
    {
        var text = Lines("using System.Diagnostics;", "", "class A", "{", "    private static void Use(bool value)", "    {", "    }", "", "    public void M(int? a)", "    {", "        Debug.Assert(a != null);", "        Use(a != null);", "    }", "}");
        var expected = Lines("using System.Diagnostics;", "", "class A", "{", "    private static void Use(bool value)", "    {", "    }", "", "    public void M(int? a)", "    {", "        Debug.Assert(a != null);", "        Use(a.HasValue);", "    }", "}");

        var fixedCode = Fix(text, ForbidKind("T-A", "null-comparison"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 12 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(11, fixedCode.NotFixed[0].Line);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A method of the file that keeps the text of its receiver, and an indexer that keeps the text of its argument, keep this. in
    /// what they are given.
    /// </summary>
    [Fact]
    public void ThisStaysInTheReceiverAndTheIndexWhoseTextIsKept()
    {
        var declarations = Lines("using System.Runtime.CompilerServices;", "", "static class Checks", "{", "    public static void Check(this int value, [CallerArgumentExpression(nameof(value))] string text = null)", "    {", "    }", "}", "", "class Box", "{", "    public string this[int value, [CallerArgumentExpression(nameof(value))] string text = null]", "    {", "        get", "        {", "            return text;", "        }", "    }", "}", "", "class A", "{", "    private int count;", "", "    public string M(Box box)", "    {");
        var text = declarations + Lines("        this.count.Check();", "        this.count = 2;", "        return box[this.count];", "    }", "}");
        var expected = declarations + Lines("        this.count.Check();", "        count = 2;", "        return box[this.count];", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccess("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 28 }, fixedCode.Fixed);
        Assert.Equal(2, fixedCode.NotFixed.Count);
        Assert.Equal(27, fixedCode.NotFixed[0].Line);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
        Assert.Equal(29, fixedCode.NotFixed[1].Line);
        Assert.Equal(Kept, fixedCode.NotFixed[1].Reason);
    }

    /// <summary>
    /// A line ending after an assertion is not part of its condition and is written; a line ending inside a condition written on
    /// two lines is, so the file keeps its line endings.
    /// </summary>
    [Fact]
    public void ALineEndingInsideTheConditionOfAnAssertionStays()
    {
        var oneLine = WithCrLf(Lines("using System.Diagnostics;", "", "class A", "{", "    void M(int a)", "    {", "        Debug.Assert(a > 0);", "    }", "}"));
        var twoLines = WithCrLf(Lines("using System.Diagnostics;", "", "class A", "{", "    void M(int a)", "    {", "        Debug.Assert(a > 0 &&", "            a < 9);", "    }", "}"));

        var written = Fix(oneLine, LineEndings("T-A", "lf"));
        var kept = Fix(twoLines, LineEndings("T-A", "lf"));

        Assert.Equal(oneLine.Replace("\r\n", "\n"), written.Text);
        Assert.Empty(written.NotFixed);
        Assert.Equal(twoLines, kept.Text);
        Assert.Empty(kept.Fixed);
        Assert.Single(kept.NotFixed);
        Assert.Equal(Kept, kept.NotFixed[0].Reason);
    }

    /// <summary>
    /// An attribute whose constructor keeps the text of its first argument keeps the .NET name in that argument, and keeps none when
    /// the attribute gives the parameter that keeps the text an argument of its own; an attribute that binds to no constructor
    /// keeps none, and the rest of the file is fixed.
    /// </summary>
    [Fact]
    public void TheNameStaysInTheArgumentWhoseTextTheConstructorOfTheAttributeKeeps()
    {
        var text = NoteAttribute() + Lines("[Note(Int32.MaxValue)]", "class A", "{", "    private Int32 count;", "}", "", "[Note(Int32.MaxValue, \"own\")]", "class B", "{", "}", "", "[Missing(Int32.MaxValue)]", "class C", "{", "}");
        var expected = NoteAttribute() + Lines("[Note(Int32.MaxValue)]", "class A", "{", "    private int count;", "}", "", "[Note(int.MaxValue, \"own\")]", "class B", "{", "}", "", "[Missing(int.MaxValue)]", "class C", "{", "}");

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 16, 19, 24 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal(7, fixedCode.NotFixed[0].Column);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// An argument named for the parameter whose text the constructor keeps stays; an argument named for another parameter while
    /// the parameter that keeps the text is given its own, and an argument that sets a property of the attribute, are fixed.
    /// </summary>
    [Fact]
    public void ANamedArgumentOfAnAttributeStaysOnlyWhenItsTextIsKept()
    {
        var text = NoteAttribute() + Lines("[Note(value: Int32.MaxValue)]", "class A", "{", "}", "", "[Note(Int32.MaxValue, text: \"own\")]", "class B", "{", "}", "", "[Note(text: \"own\", value: Int32.MaxValue)]", "class C", "{", "}", "", "[Note(1, Size = Int32.MaxValue)]", "class D", "{", "}");
        var expected = NoteAttribute() + Lines("[Note(value: Int32.MaxValue)]", "class A", "{", "}", "", "[Note(int.MaxValue, text: \"own\")]", "class B", "{", "}", "", "[Note(text: \"own\", value: int.MaxValue)]", "class C", "{", "}", "", "[Note(1, Size = int.MaxValue)]", "class D", "{", "}");

        var fixedCode = Fix(text, ForbidNetNames("T-A"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 18, 23, 28 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal(14, fixedCode.NotFixed[0].Column);
        Assert.Equal(Kept, fixedCode.NotFixed[0].Reason);
    }

    // An attribute whose constructor keeps the text of its first argument, with a property a named argument can set.
    private static string NoteAttribute()
    {
        return Lines("using System;", "using System.Runtime.CompilerServices;", "", "sealed class NoteAttribute : Attribute", "{", "    public NoteAttribute(int value, [CallerArgumentExpression(nameof(value))] string text = null)", "    {", "    }", "", "    public int Size { get; set; }", "}", "");
    }
}