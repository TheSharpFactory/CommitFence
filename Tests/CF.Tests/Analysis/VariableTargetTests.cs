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

        public class Keeper { public Keeper(Root key, out int count) { count = 1; } public Keeper(Leaf key, out long count) { count = 1; } }

        public class Closer { public Closer(object key, out int count) { count = 1; } public Closer(IDisposable key, out long count) { count = 1; } }

        public class Single { public Single(Root key, out int count) { count = 1; } public Single(Leaf key) { } }

        public record Box(Plain Made);

        public record MakerBox(Maker Made);

        public class Parent : List<Plain>
        {
            public Plain Destination;
            public Func<Plain> Source;
            public Plain Target { get; set; }
            public void Deconstruct(out Plain made, out int count) { made = null; count = 1; }
            public Plain Make() { return null; }
            public Plain MakeOf<T>() { return null; }
            public virtual Plain Turn() { return null; }
            public Root Rest;
            public Root Rise() { return null; }
            public Root RiseOf<T>() { return null; }
            public Root ToRoot() { return null; }
            public List<Root> Roots(object key) { return null; }
            public void Lend(object key, Action<Root> action) { }
            public void Deconstruct(out Root root, out int count, out int more) { root = null; count = 1; more = 1; }
            public static Root operator +(Parent left, object right) { return null; }
        }

        public static class Tool { public static T Take<T>(Func<T> make) { return default; } }

        public class Root { }

        public class Leaf : Root { }

        public static class RootParts
        {
            public static void Deconstruct(this Root root, out Plain made, out int count) { made = null; count = 1; }
            public static Plain Form(this Root root) { return null; }
            public static Root ToRoot(this List<Root> roots) { return null; }
            public static Plain FormAll(this Root[] roots) { return null; }
        }

        public class WholeGrove : List<Root> { }

        public class Whole : Parent
        {
            public Whole Next; public Plain Own; public Whole() { } public Whole(object key, out Plain made) { made = null; }
            public int this[object key, Plain made] { get { return 1; } set { } }
            public Plain this[object key] { get { return null; } set { } }
            public Plain Create(object key) { return null; }
            public Root Read(object key) { return null; }
            public void Give(object key, out Root value) { value = null; }
            public Plain Build() { return null; }
            public override Plain Turn() { return null; }
            public Box Hold(object key) { return null; }
            public void Act(object key, Action<Plain> action) { }
            public void Fill(object key, List<Plain> all) { }
            public void Keep(object key, Box box) { }
            public WholeGrove Grove;
            public List<Root> Listed;
            public Plain BuildOf<T>() { return null; }
            public Whole(object key, int more, out Root root) { root = null; }
            public void Deconstruct(out Root root, out int count, out int more, out int most) { root = null; count = 1; more = 1; most = 1; }
        }


        """;

    /// <summary>
    /// What another file adds to Half, which has the members of Whole here, and to what can take Leaf apart.
    /// </summary>
    private static string OtherFile { get; } = """
        using System;
        using System.Collections.Generic;

        public partial class Half : IDisposable
        {
            public void Dispose() { }
            public Leaf Read(string key) { return null; }
            public void Give(string key, out Leaf value) { value = null; }
            public new Maker Destination;
            public new Func<Maker> Source;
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
            public new Leaf Rest;
            public Leaf Rise(int mode = 0) { return null; }
            public new Leaf RiseOf<T>() { return null; }
            public Leaf ToRoot(int mode = 0) { return null; }
            public Leaf ToString(int mode = 0) { return null; }
            public List<Leaf> Roots(string key) { return null; }
            public void Lend(string key, Action<Leaf> action) { }
            public void Deconstruct(out Leaf root, out int count, out int more) { root = null; count = 1; more = 1; }
            public static Leaf operator +(Half left, int right) { return null; }
            public Half(string key, int more, out Leaf root) { root = null; }
        }

        public partial class HalfGrove
        {
            public new IEnumerator<Leaf> GetEnumerator() { return null; }
            public Leaf ToRoot() { return null; }
        }

        public static class LeafParts
        {
            public static void Deconstruct(this Leaf leaf, out Maker made, out int count) { made = null; count = 1; }
            public static Maker Form(this Leaf leaf) { return null; }
            public static Maker FormAll(this Leaf[] leaves) { return null; }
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
    [InlineData("half.Source = () => { return @; };")]
    [InlineData("var make = half.Source; make = () => { return @; };")]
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

        AssertTold(Wholly(code));
    }

    /// <summary>
    /// Any file can declare another extension, and what a pattern takes out of a value is not followed. Neither is a lambda
    /// with a body whose type comes from what it returns, or from the call it is given to. Nothing is asked for there,
    /// whatever the type is.
    /// </summary>
    /// <param name="code">The statements, with "@" for "new(...)".</param>
    [Theory]
    [InlineData("var (made, _) = new Leaf(); made = @;")]
    [InlineData("var made = Tool.Take(new Leaf().Form); made = @;")]
    [InlineData("var made = Tool.Take(new Leaf[1].FormAll); made = @;")]
    [InlineData("if(half is { Destination: var made }) { made = @; }")]
    [InlineData("var make = () => { if(flag) { return half.Create(\"item\"); } return @; };")]
    [InlineData("Delegate make = () => { if(flag) { return half.Create(\"item\"); } return @; };")]
    [InlineData("_ = Tool.Take(() => { if(flag) { return half.Create(\"item\"); } return @; });")]
    public void ATargetThatIsNotProvenIsSaid(string code)
    {
        AssertChanged(code);
    }

    /// <summary>
    /// What else "new(...)" is given helps to choose its constructor, so another file that changes the type of that, or what
    /// the type can be converted to, can change the "out" variable as well. Nothing is asked for then, wherever the type of
    /// "new(...)" is written. In a type that is wholly known the same code is told.
    /// </summary>
    /// <param name="code">The statements, with "#" for the type of the variable.</param>
    [Theory]
    [InlineData("var key = half.Read(\"item\"); Keeper made = new(key, out # a);")]
    [InlineData("half.Give(\"item\", out var key); Keeper made = new(key, out # a);")]
    [InlineData("Keeper made = new(half.Read(\"item\"), out # a);")]
    [InlineData("var key = half.Read(\"item\"); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("Func<Keeper> make = () => { return new(half.Read(\"item\"), out # a); };")]
    [InlineData("var key = half.Read(\"item\"); for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("Closer made = new(half, out # a);")]
    public void AVariableInNewStaysWhenAnotherFileCanChangeWhatElseIsGiven(string code)
    {
        AssertChanged(code);

        AssertTold(Wholly(code));
    }

    /// <summary>
    /// The type of an argument stays when it is written. When it does not, that does not matter as long as no other
    /// constructor takes an "out" variable.
    /// </summary>
    /// <param name="code">The statements, with "#" for the type of the variable.</param>
    [Theory]
    [InlineData("Root key = half.Read(\"item\"); Keeper made = new(key, out # a);")]
    [InlineData("Root key = half.Read(\"item\"); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("Keeper made = new((Root)half.Read(\"item\"), out # a);")]
    [InlineData("Single made = new(half.Read(\"item\"), out # a);")]
    public void AVariableInNewIsToldWhenItsConstructorStays(string code)
    {
        AssertTold(code);
    }

    /// <summary>
    /// The advice for the variable that "new(...)" is given and that for its "out" variable can be taken together. Another
    /// file gives the first one another type in one of the two forms, and with it the constructor: with a better overload of a
    /// call, with a method that can leave its argument out, or with a member that hides an inherited one, also where its name
    /// is not written. So that variable is left as it is, and the "out" variable is told as long as the other has its type
    /// written. In a type that is wholly known both are told.
    /// </summary>
    /// <param name="code">The statements, with "%" for the type of what is given and "#" for that of the "out" variable.</param>
    [Theory]
    [InlineData("% key = half.Read(\"item\"); Keeper made = new(key, out # a);")]
    [InlineData("% key = half.Read(\"item\"); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("% key = half.Read(\"item\"); for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("% key = flag ? half?.Read(\"item\") : null; Keeper made = new(key, out # a);")]
    [InlineData("half.Give(\"item\", out var one); % key = one; Keeper made = new(key, out # a);")]
    [InlineData("% key = half.Rise(); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("% key = half.Rise(); for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("% key = half.Rest; Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("% key = half.Rest; for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("foreach(% key in half.Roots(\"item\")) { Func<Keeper> make = () => { return new(key, out # a); }; }")]
    [InlineData("foreach(% key in half.Roots(\"item\")) { for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; } }")]
    [InlineData("(% key, _) = (half.Read(\"item\"), 1); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("(% key, _) = (half.Read(\"item\"), 1); for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("% key = half.RiseOf<int>(); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("foreach(% key in half.Grove) { Func<Keeper> make = () => { return new(key, out # a); }; }")]
    [InlineData("(% key, _, _) = half; Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("foreach((% key, _, _) in new[] { half }) { Func<Keeper> make = () => { return new(key, out # a); }; }")]
    [InlineData("foreach(var one in half.Grove) { % key = one; Func<Keeper> make = () => { return new(key, out # a); }; }")]
    [InlineData("_ = new Half(\"item\", 1, out var one); % key = one; Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("half.Lend(\"item\", one => { % key = one; Func<Keeper> make = () => { return new(key, out # a); }; });")]
    [InlineData("% key = half + 1; Func<Keeper> make = () => { return new(key, out # a); };")]
    public void WhatIsGivenStaysWhenAnotherFileCanChangeItsType(string code)
    {
        AssertGiven(code, "var off var", "type off type", "elsewhere");
    }

    /// <summary>
    /// The same goes for a method that is named after the type it returns, as "ToRoot" is: one of that name in another file can
    /// return another type.
    /// </summary>
    /// <param name="code">The statements, with "%" for the type of what is given and "#" for that of the "out" variable.</param>
    [Theory]
    [InlineData("% key = half.ToRoot(); Func<Keeper> make = () => { return new(key, out # a); };")]
    [InlineData("% key = half.ToRoot(); for(Keeper made = flag ? new(key, out # a) : null; flag;) { break; }")]
    [InlineData("% key = half?.Next.ToRoot(); Func<Keeper> make = () => { return new(key, out # a); };")]
    public void WhatAConversionGivesStaysWhenAnotherFileCanChangeItsType(string code)
    {
        AssertGiven(code, "var var var", "type type type", "apparent");
    }

    /// <summary>
    /// The same for a variable alone: another file can hide "ToString" of "object", and its method comes before an extension.
    /// </summary>
    /// <param name="type">The type of the variable, as long as there is no other file.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("string", "half.ToString()")]
    [InlineData("Root", "half.Grove.ToRoot()")]
    public void AConversionStaysWhenAnotherFileCanTakeItsPlace(string type, string value)
    {
        var written = type + " a = " + value + ";";
        var inferred = "var a = " + value + ";";
        var other = VariableDeclarationTests.Parsed(OtherFile);

        Assert.EndsWith(": " + type, VariableDeclarationTests.CallsIn(Sample(inferred, "")), StringComparison.Ordinal);
        Assert.EndsWith(": Leaf", VariableDeclarationTests.CallsIn(Sample(inferred, ""), other), StringComparison.Ordinal);

        Assert.Equal("?", Found("var var var", Sample(written, "")));
        Assert.Equal("?", Found("type type type", Sample(inferred, "")));

        // on the type that is wholly known both forms are the same code, and it is told both ways
        var wholeWritten = Wholly(written);
        var wholeInferred = Wholly(inferred);

        Assert.Equal(VariableDeclarationTests.CallsIn(Sample(wholeWritten, ""), other), VariableDeclarationTests.CallsIn(Sample(wholeInferred, ""), other));
        Assert.EndsWith(": " + type + " in " + wholeWritten, Found("var var var", Sample(wholeWritten, "")), StringComparison.Ordinal);
        Assert.EndsWith(": var in " + wholeInferred, Found("type type type", Sample(wholeInferred, "")), StringComparison.Ordinal);
    }

    /// <summary>
    /// The same goes for a variable that a pattern takes out of a value, by the name of a member or as one of the parts.
    /// </summary>
    /// <param name="pattern">The pattern, which declares "one".</param>
    [Theory]
    [InlineData("{ Rest: var one }")]
    [InlineData("var (one, _, _)")]
    public void WhatAPatternTakesOutStaysWhenAnotherFileCanChangeIt(string pattern)
    {
        var code = "if(half is " + pattern + ") { % a = one; }";
        var other = VariableDeclarationTests.Parsed(OtherFile);

        Assert.Equal(": Root", VariableDeclarationTests.CallsIn(Sample(code.Replace("%", "Root", StringComparison.Ordinal), ""), other));
        Assert.Equal(": Leaf", VariableDeclarationTests.CallsIn(Sample(code.Replace("%", "var", StringComparison.Ordinal), ""), other));

        Assert.Equal("?", Found("off off var", Sample(code.Replace("%", "Root", StringComparison.Ordinal), "")));
        Assert.Equal("?", Found("off off type", Sample(code.Replace("%", "var", StringComparison.Ordinal), "")));

        AssertKept("Root", Wholly(code));
    }

    /// <summary>
    /// A partial type does not keep a variable from being told when no other file can change what it gets: a member that the
    /// type declares itself, without arguments or with those it takes just as they are. An extension of a type that is wholly
    /// known counts as known too, and nothing can be added to an array.
    /// </summary>
    /// <param name="type">The type of the variable.</param>
    /// <param name="code">The statement, with "%" for the type of the variable.</param>
    [Theory]
    [InlineData("Root", "% a = half.Read(new object());")]
    [InlineData("Plain", "% a = half[new object()];")]
    [InlineData("Plain", "% a = half.Build();")]
    [InlineData("Plain", "% a = half.BuildOf<int>();")]
    [InlineData("Plain", "% a = half.Own;")]
    [InlineData("Root", "foreach(% a in half.Listed) { }")]
    [InlineData("Root", "(% a, _, _, _) = half;")]
    [InlineData("Plain", "% a = new Root().Form();")]
    [InlineData("int", "% a = new int[1, 1].GetLength(0);")]
    [InlineData("object", "% a = new int[1].Clone();")]
    public void AVariableIsToldWhenAnotherFileCannotChangeIt(string type, string code)
    {
        AssertKept(type, code);
    }

    /// <summary>
    /// A type that is written stays, also around a list or a member that the partial type declares itself, and as what a
    /// lambda has to return. So does the signature of a function pointer, and that of the only
    /// method of its name, as "var" takes no second one.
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
    [InlineData("Func<Plain> make = () => { if(flag) { return null; } return @; };")]
    [InlineData("Func<Plain> make = null; make = delegate { return flag ? @ : null; };")]
    [InlineData("Func<object, Plain> make = key => { return @; };")]
    [InlineData("Func<Func<Plain>> make = () => { return () => { return @; }; };")]
    [InlineData("var make = (Func<Plain>)(() => { return @; });")]
    [InlineData("var make = Plain () => { return @; };")]
    [InlineData("Maker Inner() { Func<Plain> make = () => { return @; }; return null; } Inner();")]
    [InlineData("for(Plain made = flag ? @ : null; flag;) { break; }")]
    [InlineData("for(Func<Plain> make = () => { return @; }; flag;) { break; }")]
    [InlineData("unsafe { delegate*<Plain, void> give = null; give(@); }")]
    public void AVariableInNewIsToldWhereTheTypeIsWritten(string code)
    {
        AssertTold(code);
    }

    // the "out" variable is told, but not the one that is given; on the type that is wholly known both are
    private static void AssertGiven(string code, string toVar, string toType, string decidedBy)
    {
        var written = code.Replace("%", "Root", StringComparison.Ordinal);
        var inferred = code.Replace("%", "var", StringComparison.Ordinal);
        var other = VariableDeclarationTests.Parsed(OtherFile);

        // the "out" variable alone changes nothing, and both together do
        AssertTold(written);

        Assert.EndsWith(": int", VariableDeclarationTests.CallsIn(Sample(written, "int"), other), StringComparison.Ordinal);
        Assert.EndsWith(": long", VariableDeclarationTests.CallsIn(Sample(inferred, "var"), other), StringComparison.Ordinal);

        Assert.Equal("built-in: int in out int a?", Found(toVar, Sample(written, "int")));
        Assert.Equal("?", Found(toType, Sample(inferred, "var")));

        var wholeWritten = Sample(Wholly(written), "int");
        var wholeInferred = Sample(Wholly(inferred), "var");

        Assert.Equal(VariableDeclarationTests.CallsIn(wholeWritten, other), VariableDeclarationTests.CallsIn(wholeInferred, other));
        Assert.StartsWith("built-in: int in out int a; " + decidedBy + ": Root in ", Found(toVar, wholeWritten), StringComparison.Ordinal);
        Assert.StartsWith("built-in: var in out var a; " + decidedBy + ": var in ", Found(toType, wholeInferred), StringComparison.Ordinal);
    }

    // both forms of a variable are the same code, with the second file as well, and it is told both ways
    private static void AssertKept(string type, string code)
    {
        var written = Sample(code.Replace("%", type, StringComparison.Ordinal), "");
        var inferred = Sample(code.Replace("%", "var", StringComparison.Ordinal), "");
        var other = VariableDeclarationTests.Parsed(OtherFile);

        Assert.Equal(VariableDeclarationTests.CallsIn(written, other), VariableDeclarationTests.CallsIn(inferred, other));

        var toVar = Found("var off var", written);
        var toType = Found("type off type", inferred);

        Assert.Contains(": " + type + " in ", toVar, StringComparison.Ordinal);
        Assert.Contains(": var in ", toType, StringComparison.Ordinal);
        Assert.DoesNotContain("?", toVar + toType, StringComparison.Ordinal);
    }

    // the same code on the type that is wholly known
    private static string Wholly(string code)
    {
        return code.Replace("Half", "Whole", StringComparison.Ordinal).Replace("half", "whole", StringComparison.Ordinal);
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
        var body = code.Replace("@", "new(\"item\", out # a)", StringComparison.Ordinal).Replace("#", type, StringComparison.Ordinal);

        return VariableDeclarationTests.Parsed(Members + half + "public class Case\n{\npublic void Run(Whole whole, Half half, bool flag)\n{\n" + body + "\n}\n}\n");
    }
}