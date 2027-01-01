using System;
using Microsoft.CodeAnalysis;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// IDE0007 and IDE0008 for an "out" variable in "new(...)", whose constructor depends on the type that the place around it
/// gives. Each sample is compiled alone and with a second file that can change that type.
/// </summary>
public sealed class VariableTargetTests
{
    /// <summary>
    /// The members the samples use. "int" and "var" choose the same constructor of Plain, and two different ones of Maker.
    /// </summary>
    private static string Members { get; } = """
        using System;
        using System.Collections.Generic;

        public class Plain { public Plain Made; public Plain(object key, out int count) { count = 1; } }

        public class Maker { public Maker Made; public Maker(object key, out int count) { count = 1; } public Maker(string key, out long count) { count = 1; } }

        public record Box(Plain Made);

        public record MakerBox(Maker Made);

        public class Parent : List<Plain>
        {
            public Plain Destination;
            public Plain Target { get; set; }
            public void Deconstruct(out Plain made, out int count) { made = null; count = 1; }
            public Plain Make() { return null; }
            public Plain MakeOf<T>() { return null; }
            public virtual Plain Turn() { return null; }
        }

        public static class Tool { public static T Take<T>(Func<T> make) { return default; } }

        public class Root { }

        public class Leaf : Root { }

        public static class RootParts
        {
            public static void Deconstruct(this Root root, out Plain made, out int count) { made = null; count = 1; }
            public static Plain Form(this Root root) { return null; }
        }

        public class Whole : Parent
        {
            public Whole Next; public Plain Own; public Whole() { } public Whole(object key, out Plain made) { made = null; }
            public int this[object key, Plain made] { get { return 1; } set { } }
            public Plain this[object key] { get { return null; } set { } }
            public Plain Create(object key) { return null; }
            public Plain Build() { return null; }
            public override Plain Turn() { return null; }
            public Box Hold(object key) { return null; }
            public void Act(object key, Action<Plain> action) { }
            public void Fill(object key, List<Plain> all) { }
            public void Keep(object key, Box box) { }
        }


        """;

    /// <summary>
    /// What another file adds to Half, which has the members of Whole here, and to what can take Leaf apart.
    /// </summary>
    private static string OtherFile { get; } = """
        using System;
        using System.Collections.Generic;

        public partial class Half
        {
            public new Maker Destination;
            public new Maker Target { get; set; }
            public Half(string key, out Maker made) { made = null; }
            public int this[string key, Maker made] { get { return 1; } set { } }
            public Maker this[string key] { get { return null; } set { } }
            public Maker Create(string key) { return null; }
            public MakerBox Hold(string key) { return null; }
            public void Act(string key, Action<Maker> action) { }
            public void Fill(string key, List<Maker> all) { }
            public void Keep(string key, MakerBox box) { }
            public void Add(Maker made) { }
            public void Deconstruct(out Maker made, out int count) { made = null; count = 1; }
            public new IEnumerator<Maker> GetEnumerator() { return null; }
            public new Maker Make() { return null; }
            public new Maker MakeOf<T>() { return null; }
        }

        public static class LeafParts
        {
            public static void Deconstruct(this Leaf leaf, out Maker made, out int count) { made = null; count = 1; }
            public static Maker Form(this Leaf leaf) { return null; }
        }
        """;

    /// <summary>
    /// "new(...)" gets its type from a call, a member, a loop or a deconstruction, at once or through a variable, and from a
    /// method that is not called but gives a delegate its signature. Another
    /// file can have a better one when the type that is looked in is partial. Both forms then compile and choose other
    /// constructors, so neither is asked for. In a type that is wholly known the same code is told.
    /// </summary>
    /// <param name="code">The statements, with "@" for "new(...)".</param>
    [Theory]
    [InlineData("_ = half[\"item\", @];")]
    [InlineData("_ = half?[\"item\", @];")]
    [InlineData("_ = half?.Next[\"item\", @];")]
    [InlineData("_ = new Half { [\"item\", @] = 1 };")]
    [InlineData("half[\"item\"] = @;")]
    [InlineData("var made = half.Create(\"item\"); made = @;")]
    [InlineData("var one = half.Create(\"item\"); var made = one; made ??= (flag ? null : @);")]
    [InlineData("_ = new Half(\"item\", out var made); made = @;")]
    [InlineData("half.Create(\"item\")?.Made = @;")]
    [InlineData("half.Act(\"item\", made => { made = @; });")]
    [InlineData("var made = half.Create(\"item\") ?? @;")]
    [InlineData("var made = 1 switch { 1 => half.Create(\"item\"), _ => @ };")]
    [InlineData("var made = new[] { half.Create(\"item\"), @ };")]
    [InlineData("half.Destination = @;")]
    [InlineData("half?.Next.Target = @;")]
    [InlineData("_ = new Half { Destination = @ };")]
    [InlineData("half.Fill(\"item\", [@]);")]
    [InlineData("half.Fill(\"item\", new() { @ });")]
    [InlineData("_ = new Half { @ };")]
    [InlineData("var box = half.Hold(\"item\"); box = box with { Made = @ };")]
    [InlineData("var (made, _) = new Half(); made = @;")]
    [InlineData("foreach(var made in half) { made.Made = @; }")]
    [InlineData("var make = half.Make; var made = make(); made = @;")]
    [InlineData("var make = half.MakeOf<int>; var made = make(); made = @;")]
    [InlineData("var made = Tool.Take(half.Make); made = @;")]
    [InlineData("var made = Tool.Take(half.MakeOf<int>); made = @;")]
    public void AVariableInNewStaysWhenAnotherFileCanChangeItsTarget(string code)
    {
        AssertChanged(code);

        var whole = code.Replace("Half", "Whole", StringComparison.Ordinal).Replace("half", "whole", StringComparison.Ordinal);

        AssertTold(whole);
    }

    /// <summary>
    /// Any file can declare another extension, and what a pattern takes out of a value is not followed. Nothing is asked for
    /// there, whatever the type is.
    /// </summary>
    /// <param name="code">The statements, with "@" for "new(...)".</param>
    [Theory]
    [InlineData("var (made, _) = new Leaf(); made = @;")]
    [InlineData("var made = Tool.Take(new Leaf().Form); made = @;")]
    [InlineData("if(half is { Destination: var made }) { made = @; }")]
    public void ATargetThatIsNotProvenIsSaid(string code)
    {
        AssertChanged(code);
    }

    /// <summary>
    /// A type that is written stays, also around a list or a member that the partial type declares itself. So does the
    /// signature of a function pointer, and that of the only method of its name, as "var" takes no second one.
    /// </summary>
    /// <param name="code">The statements, with "@" for "new(...)".</param>
    [Theory]
    [InlineData("Plain made = @;")]
    [InlineData("Plain made = null; made = @;")]
    [InlineData("half.Own = @;")]
    [InlineData("var make = half.Build; var made = make(); made = @;")]
    [InlineData("var make = half.Turn; var made = make(); made = @;")]
    [InlineData("List<Plain> all = [@];")]
    [InlineData("Plain[] all = { @ };")]
    [InlineData("half.Fill(\"item\", new List<Plain> { @ });")]
    [InlineData("var made = (Plain)(flag ? @ : null);")]
    [InlineData("Box box = new Box(null); box = box with { Made = @ };")]
    [InlineData("Func<Plain> make = () => @;")]
    [InlineData("unsafe { delegate*<Plain, void> give = null; give(@); }")]
    public void AVariableInNewIsToldWhereTheTypeIsWritten(string code)
    {
        AssertTold(code);
    }

    // the second file gives "a" another type in one of the two forms, and neither is asked for without it
    private static void AssertChanged(string code)
    {
        var written = Sample(code, "int");
        var inferred = Sample(code, "var");
        var other = VariableDeclarationTests.Parsed(OtherFile);

        Assert.EndsWith(": int", VariableDeclarationTests.CallsIn(written, other), StringComparison.Ordinal);
        Assert.EndsWith(": long", VariableDeclarationTests.CallsIn(inferred, other), StringComparison.Ordinal);

        Assert.Equal("?", Found("var off off", written));
        Assert.Equal("?", Found("type off off", inferred));
    }

    // the two forms are the same code, with the second file as well, and the one that is not wanted is told
    private static void AssertTold(string code)
    {
        var written = Sample(code, "int");
        var inferred = Sample(code, "var");
        var other = VariableDeclarationTests.Parsed(OtherFile);

        Assert.Equal(VariableDeclarationTests.CallsIn(written, other), VariableDeclarationTests.CallsIn(inferred, other));

        Assert.Equal("built-in: int in out int a", Found("var off off", written));
        Assert.Equal("built-in: var in out var a", Found("type off off", inferred));
    }

    private static string Found(string preferences, SyntaxTree tree)
    {
        return VariableDeclarationTests.FoundAmong(VariableDeclarationTests.Options(preferences), new SyntaxTree[] { tree });
    }

    // Half is Whole again, but partial
    private static SyntaxTree Sample(string code, string type)
    {
        var whole = Members.AsSpan().Slice(Members.AsSpan().IndexOf("public class Whole")).ToString();
        var half = whole.Replace("class Whole", "partial class Half", StringComparison.Ordinal).Replace("Whole", "Half", StringComparison.Ordinal);
        var body = code.Replace("@", "new(\"item\", out " + type + " a)", StringComparison.Ordinal);

        return VariableDeclarationTests.Parsed(Members + half + "public class Case\n{\npublic void Run(Whole whole, Half half, bool flag)\n{\n" + body + "\n}\n}\n");
    }
}