using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Code;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The places are the ones the SDK reports for IDE0036.
/// </summary>
public sealed class ModifierOrderingTests
{
    private static string Usual { get; } = "public,private,protected,internal,static,extern,new,virtual,abstract,sealed,override,readonly,unsafe,volatile,async";

    /// <summary>
    /// The first modifier is marked when the preference carries a severity to show, and all of them otherwise. A change to
    /// any of them reaches the finding, also on another line; attributes and comments around them do not belong to it.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="first">The place of the first modifier.</param>
    /// <param name="all">The place of all of them.</param>
    [Theory]
    [InlineData("static public class A { }\n", "1:1-1:7", "1:1-1:14")]
    [InlineData("#line 90 \"other.cs\"\r\n[System.Obsolete]\r\n/* a */ sealed // b\r\n    internal\r\n    partial class A { }\r\n", "3:9-3:15", "3:9-5:12")]
    public void TheModifiersAreMarked(string text, string first, string all)
    {
        Assert.Equal(first + " in " + all, Told(text, Usual, true));
        Assert.Equal(all + " in " + all, Told(text, Usual, false));
    }

    /// <summary>
    /// Every kind of declaration in a type is looked at, a type in it included.
    /// </summary>
    /// <param name="member">The declaration, its modifiers out of order.</param>
    /// <param name="modifiers">Those modifiers.</param>
    [Theory]
    [InlineData("readonly static int F;", "readonly static")]
    [InlineData("internal protected int F;", "internal protected")]
    [InlineData("static public event Action E;", "static public")]
    [InlineData("override public event Action E { add { } remove { } }", "override public")]
    [InlineData("required public int P { get; set; }", "required public")]
    [InlineData("public int P { get; internal protected set; }", "internal protected")]
    [InlineData("virtual public int this[int i] { get { return i; } }", "virtual public")]
    [InlineData("public int this[int i] { protected private get { return i; } set { } }", "protected private")]
    [InlineData("async static public void M() { }", "async static public")]
    [InlineData("unsafe public A() { }", "unsafe public")]
    [InlineData("static public A operator +(A a, A b) { return a; }", "static public")]
    [InlineData("static public implicit operator int(A a) { return 0; }", "static public")]
    [InlineData("unsafe public delegate void D(int* p);", "unsafe public")]
    [InlineData("static private class N { }", "static private")]
    [InlineData("readonly public record struct N;", "readonly public")]
    [InlineData("static internal enum N { One }", "static internal")]
    [InlineData("interface N { abstract static void M(); }", "abstract static")]
    public void EveryKindOfDeclarationIsLookedAt(string member, string modifiers)
    {
        var start = member.AsSpan().IndexOf(modifiers, StringComparison.Ordinal) + 5;
        var place = "3:" + start + "-3:" + (start + modifiers.Length);

        Assert.Equal(place + " in " + place, Told("class A\n{\n    " + member + "\n}\n", Usual, false));
    }

    /// <summary>
    /// Nothing is asked of modifiers in order, of the usual pairs of access modifiers, nor of a local function or a lambda.
    /// </summary>
    /// <param name="member">The declaration.</param>
    [Theory]
    [InlineData("int f;")]
    [InlineData("protected internal static readonly int F;")]
    [InlineData("private protected volatile int F;")]
    [InlineData("public required int P { get; protected internal set; }")]
    [InlineData("public sealed override void M() { }")]
    [InlineData("public readonly ref partial struct N { }")]
    [InlineData("public static async void M() { async static void L() { } Action l = async static () => { }; }")]
    public void ModifiersInOrderAreLeftAlone(string member)
    {
        Assert.Equal("", Told("class A\n{\n    " + member + "\n}\n", Usual, false));
    }

    /// <summary>
    /// A modifier the preference does not list goes after the listed ones, in any order among its like, and "partial" goes
    /// last even when it is listed first.
    /// </summary>
    /// <param name="order">The preference.</param>
    /// <param name="modifiers">The modifiers of a class.</param>
    /// <param name="inOrder">Whether they are left alone.</param>
    [Theory]
    [InlineData("static,public", "static public", true)]
    [InlineData("static,public", "public static", false)]
    [InlineData("public,static", "sealed internal", true)]
    [InlineData("public,static", "unsafe public", false)]
    [InlineData("partial,public,static", "public static partial", true)]
    [InlineData("partial,public,static", "static public partial", false)]
    public void ThePreferenceDecidesTheOrder(string order, string modifiers, bool inOrder)
    {
        var place = "1:1-1:" + (modifiers.Length + 1);

        Assert.Equal(inOrder ? "" : place + " in " + place, Told(modifiers + " class A { }\n", order, false));
    }

    /// <summary>
    /// Each declaration is told once, from the top of the file to the bottom, through nested namespaces and types.
    /// </summary>
    [Fact]
    public void TheFindingsFollowTheFile()
    {
        var text = "namespace A\n{\n    static public class B\n    {\n        sealed internal class C\n        {\n            static public int P { get; internal protected set; }\n        }\n\n        static public int F;\n    }\n\n    namespace D { static public class E { } }\n}\n\nabstract public class G { }\n";

        Assert.Equal(
            "3:5-3:11 in 3:5-3:18; 5:9-5:15 in 5:9-5:24; 7:13-7:19 in 7:13-7:26; 7:40-7:48 in 7:40-7:58; 10:9-10:15 in 10:9-10:22; 13:19-13:25 in 13:19-13:32; 16:1-16:9 in 16:1-16:16",
            Told(text, Usual, true));
    }

    private static string Told(string text, string order, bool hasVisibleSuffix)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var option = new StyleOption { Choice = StylePreference.ModifiersInOrder, Order = ModifierOrder.Read(order), HasVisibleSuffix = hasVisibleSuffix };
        var told = new List<string>();

        foreach(var match in ModifierOrdering.Find(tree, option))
        {
            told.Add(Written(match.Location) + " in " + Written(match.Reach));
        }

        return string.Join("; ", told);
    }

    private static string Written(SourceSpan span)
    {
        return span.StartLine + ":" + span.StartColumn + "-" + span.EndLine + ":" + span.EndColumn;
    }
}