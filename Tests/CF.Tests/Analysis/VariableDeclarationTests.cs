using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Style;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// IDE0007 and IDE0008 for the variables of a "foreach", of "out" arguments and of deconstructions, on code the compiler
/// binds against the installed .NET. An answer names the preference that decided, the type marked and the code a change has
/// to touch, and ends in "?" when a variable was left alone because the file does not tell enough.
/// </summary>
public sealed class VariableDeclarationTests
{
    private static readonly IReadOnlyList<MetadataReference> _references = LoadReferences();

    /// <summary>
    /// The members the samples use. A sample is the body of a method of Case, or a member of it.
    /// </summary>
    private static string Members { get; } = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;

        public class Thing
        {
            public Thing Next;
            public Thing() { }
            public Thing(out int value) { value = 1; }
            public static Thing Create() { return null; }
            public static void Give(int number, out Thing value) { value = null; }
            public bool Get(out int value) { value = 1; return true; }
            public bool Take(out int value) { value = 1; return true; }
            public bool Take(out string value) { value = ""; return true; }
        }

        public class Amount { public static implicit operator Amount(int value) { return null; } }

        public class Text { public bool Get(out string value) { value = ""; return true; } }

        public class Pair { public void Deconstruct(out int a, out Thing b) { a = 1; b = null; } }

        public class Loose { public void Deconstruct(out int a, out dynamic b) { a = 1; b = 1; } }

        public class Either { public Either(out int value) { value = 1; } public Either(out string value) { value = ""; } }

        public class Twin
        {
            public Twin(out int one, out int two) { one = 1; two = 1; }
            public Twin(out string one, out string two) { one = ""; two = ""; }
        }

        public ref struct Spans
        {
            public Spans GetEnumerator() { return this; }
            public bool MoveNext() { return false; }
            public Span<int> Current { get { return default; } }
        }

        public static class Ext { public static bool Read(this Thing thing, out int value) { value = 1; return true; } extension(Thing thing) { public int this[Thing made] => 1; } }

        public partial class Open
        {
            public Open() { }
            public Open(out int value) { value = 1; }
            public bool Get(out int value) { value = 1; return true; }
            public static object Of(string text) { return null; }
            public static Thing[] Many(string text) { return null; }
            public static void Fill(string text, out Thing value) { value = null; }
            public static void Read(string text, out Amount value) { value = null; }
            public static Amount One(string text) { return null; }
            public static void Note(object text, out int value) { value = 1; }
            public static (Amount, int) Both(string text) { return (null, 1); }
            public static void Make(string text, Thing made) { }
        }

        public class Wide : Open { public bool Own(out int value) { value = 1; return true; } }

        public static class Tool
        {
            public static List<dynamic> Dynamics;
            public static dynamic Dynamic;
            public static List<(int x, Thing y)> Named;
            public static IAsyncEnumerable<Thing> Later;
            public static Dictionary<string, Thing> Map;
            public static void Number(out int value) { value = 1; }
            public static void Over(out int value) { value = 1; }
            public static void Over(out string value) { value = ""; }
            public static void Fill<T>(out T value) { value = default; }
            public static void Both<T>(out T a, out T b) { a = default; b = default; }
            public static void Pairs<T>(out T one, out List<T> all) { one = default; all = null; }
            public static void Like<T>(T like, out T value) { value = like; }
            public static void ListOf<T>(T one, out List<T> value) { value = null; }
            public static void Two(out int value, int other) { value = 1; }
            public static void Make(Thing made) { }
            public static void Any(out dynamic value) { value = 1; }
            public static void Tuple(out (int x, Thing y) value) { value = (1, null); }
            public static bool Pick(Func<Thing, bool> f) { return true; }
            public static bool Pick(Func<Text, bool> f) { return true; }
        }

        public class Case : Thing
        {

        """;

    /// <summary>
    /// Methods of which another one can fit once the type of a variable is written, or no longer is. A sample is the body of
    /// Run.
    /// </summary>
    private static string Overloads { get; } = """
        using System;

        public class Keeper { public int Count; public (int, int) Both; public int[] All; public bool Get(out int value) { value = 1; return true; } }

        public class Finder { public string Count; public (string, int) Both; public string[] All; public bool Get<T>(out T value) { value = default; return true; } }

        public class Reader { public long Count; public bool Get(out long value) { value = 1; return true; } }

        public class Slim { public short Count; public (short, short) Both; }

        public class Maker { public Maker Made; public Maker(object key, out int count) { count = 1; } public Maker(string key, out long count) { count = 1; } }

        public class Store
        {
            public Store Next;
            public bool Save(object key, out int count) { count = 1; return true; }
            public bool Save<T>(string key, out T count) { count = default; return true; }
            public bool Keep(object key, out int count) { count = 1; return true; }
            public bool Keep(object key, out string count) { count = ""; return true; }
            public bool Hold(object key, out int count) { count = 1; return true; }
            public bool Hold<T>(object key, out T count) { count = default; return true; }
            public bool Fill<T>(T key, out int count) { count = 1; return true; }
            public bool Find(object key, Func<Keeper, bool> test) { return true; }
            public bool Find(string key, Func<Finder, bool> test) { return true; }
            public bool Seek(object key, Func<Keeper, bool> test) { return true; }
            public bool Seek(string key, Func<Reader, bool> test) { return true; }
            public bool Either(object key, Func<Keeper, bool> one, Func<Keeper, bool> two) { return true; }
            public bool Either(string key, Func<Finder, bool> one, Func<Finder, bool> two) { return true; }
            public bool Pick(object key, out int one, Func<Keeper, bool> test) { one = 1; return true; }
            public bool Pick<T>(string key, out T one, Func<Finder, bool> test) { one = default; return true; }
            public bool Trim(object key, Func<Keeper, bool> test) { return true; }
            public bool Trim(string key, Func<Slim, bool> test) { return true; }
            public bool Each(Func<Keeper, bool> test) { return true; }
            public bool Late(object key, Func<Func<Keeper, bool>> test) { return true; }
            public bool Late(string key, Func<Func<Finder, bool>> test) { return true; }
            public bool this[object key, Func<Keeper, bool> test] { get { return true; } set { } }
            public bool this[string key, Func<Finder, bool> test] { get { return true; } set { } }
            public bool this[object key, Func<Keeper, bool> one, Func<Keeper, bool> two] { get { return true; } }
            public bool this[string key, Func<Finder, bool> one, Func<Finder, bool> two] { get { return true; } }
            public bool Two(object key, out int one, out int two) { one = 1; two = 1; return true; }
            public bool Two<T, U>(string key, out T one, out U two) { one = default; two = default; return true; }

            public static bool Grow(ref int value) { return true; }

            public void Run(Store store)
            {

        """;

    /// <summary>
    /// The file that is missing wherever Sibling is not known.
    /// </summary>
    private static string SiblingFile { get; } = """
        using System.Collections.Generic;

        public class Sibling
        {
            public int Value;
            public List<Thing> Things;
            public Sibling() { }
            public Sibling(out int value) { value = 1; }
            public bool Get(out int value) { value = 1; return true; }
            public void Deconstruct(out int a, out Thing b) { a = 1; b = null; }
        }

        public partial class Open
        {
            public bool Get(out string value) { value = ""; return true; }
            public static int Of(int value) { return value; }
            public static object[] Many(int value) { return null; }
            public static void Fill(int value, out object found) { found = null; }
            public static void Read(int value, out int found) { found = 1; }
            public static int One(int value) { return 1; }
            public static void Note<T>(string text, out T value) { value = default; }
            public static (int, int) Both(int value) { return (1, 1); }
            public static void Make(int value, Either made) { }
        }
        """;

    /// <summary>
    /// The preference for built-in types decides, or else the one for the rest, in both directions. None of these variables
    /// has an apparent type, even next to "new". In each code "#" is the type or "var".
    /// </summary>
    /// <param name="type">The type of the variable.</param>
    /// <param name="decidedBy">The preference that decides.</param>
    /// <param name="code">The statement.</param>
    /// <param name="reach">The code a change has to touch.</param>
    [Theory]
    [InlineData("int", "built-in", "foreach(# a in numbers) { }", "foreach(# a in numbers)")]
    [InlineData("char", "built-in", "foreach(# a in \"text\") { }", "foreach(# a in \"text\")")]
    [InlineData("Thing", "elsewhere", "foreach(# a in new Thing[1]) { }", "foreach(# a in new Thing[1])")]
    [InlineData("dynamic", "elsewhere", "foreach(# a in Tool.Dynamics) { }", "foreach(# a in Tool.Dynamics)")]
    [InlineData("(int x, Thing y)", "elsewhere", "foreach(# a in Tool.Named) { }", "foreach(# a in Tool.Named)")]
    [InlineData("Thing", "elsewhere", "await foreach(# a in Tool.Later) { }", "await foreach(# a in Tool.Later)")]
    [InlineData("int", "built-in", "foreach(ref # a in numbers.AsSpan()) { }", "foreach(ref # a in numbers.AsSpan())")]
    [InlineData("int", "built-in", "Tool.Number(out # a);", "out # a")]
    [InlineData("Int32", "built-in", "Tool.Number(out # _);", "out # _")]
    [InlineData("Thing", "elsewhere", "Tool.Map.TryGetValue(\"a\", out # a);", "out # a")]
    [InlineData("Thing", "elsewhere", "Tool.Fill<Thing>(out # a);", "out # a")]
    [InlineData("List<int>", "elsewhere", "Tool.ListOf(1, out # a);", "out # a")]
    [InlineData("int", "built-in", "(# a, _) = new Pair();", "(# a, _) = new Pair()")]
    [InlineData("Thing", "elsewhere", "(_, # a) = new Pair();", "(_, # a) = new Pair()")]
    [InlineData("Thing", "elsewhere", "(# a, _) = (new Thing(), 1);", "(# a, _) = (new Thing(), 1)")]
    [InlineData("Thing", "elsewhere", "(_, (# a, _)) = (1, (given, 2));", "(_, (# a, _)) = (1, (given, 2))")]
    [InlineData("int", "built-in", "(# _, _) = (1, 2);", "(# _, _) = (1, 2)")]
    [InlineData("dynamic", "elsewhere", "(_, # a) = new Loose();", "(_, # a) = new Loose()")]
    [InlineData("Thing", "elsewhere", "foreach((_, # a) in Tool.Map) { }", "foreach((_, # a) in Tool.Map)")]
    [InlineData("int", "built-in", "for((# a, _) = (0, 0); flag; ) { }", "(# a, _) = (0, 0)")]
    [InlineData("int", "built-in", "Thing made = new(out # a);", "out # a")]
    [InlineData("Int32", "built-in", "given = new(out # _);", "out # _")]
    [InlineData("int", "built-in", "for(Thing made = new(out # a); flag; ) { }", "out # a")]
    [InlineData("int", "built-in", "for(Thing made = flag ? new(out # a) : null; flag; ) { }", "out # a")]
    [InlineData("int", "built-in", "Func<Thing> make = () => { return new(out # a); };", "out # a")]
    [InlineData("int", "built-in", "IEnumerable<Thing> Made() { yield return flag ? new(out # a) : null; }", "out # a")]
    public void OneOfTwoPreferencesDecidesInBothDirections(string type, string decidedBy, string code, string reach)
    {
        var written = code.Replace("#", type, StringComparison.Ordinal);
        var inferred = code.Replace("#", "var", StringComparison.Ordinal);
        var others = string.CompareOrdinal(decidedBy, "elsewhere") == 0 ? "{1} {1} {0}" : "{0} {1} {1}";

        Assert.Equal(decidedBy + ": " + type + " in " + reach.Replace("#", type, StringComparison.Ordinal), Told(Filled(others, "var", "type"), written));
        Assert.Equal("", Told(Filled(others, "type", "var"), written));
        Assert.Equal("", Told(Filled(others, "off", "var"), written));

        Assert.Equal(decidedBy + ": var in " + reach.Replace("#", "var", StringComparison.Ordinal), Told(Filled(others, "type", "var"), inferred));
        Assert.Equal("", Told(Filled(others, "var", "type"), inferred));
        Assert.Equal("", Told(Filled(others, "off", "type"), inferred));

        Assert.Empty(ErrorsOf(Compiled(Sample(written), Parsed(SiblingFile))));
        Assert.Empty(ErrorsOf(Compiled(Sample(inferred), Parsed(SiblingFile))));
    }

    /// <summary>
    /// The type alone is marked, with its "?" and without "ref". A change counts in the header of a loop but not in its body,
    /// in one "out" argument but not in the rest of the call, and in the whole deconstruction.
    /// </summary>
    /// <param name="code">The statement.</param>
    /// <param name="expected">What is told.</param>
    [Theory]
    [InlineData("foreach(Thing? a in new Thing[1])\n{\n}", "elsewhere: Thing? in foreach(Thing? a in new Thing[1])")]
    [InlineData("foreach(ref readonly int a in\nnumbers.AsSpan()) flag = true;", "built-in: int in foreach(ref readonly int a in\nnumbers.AsSpan())")]
    [InlineData("foreach((int? a, _) in new (int?, int)[1]) { flag = true; }", "built-in: int? in foreach((int? a, _) in new (int?, int)[1])")]
    [InlineData("Tool.Map.TryGetValue(\"a\", out Thing? a);", "elsewhere: Thing? in out Thing? a")]
    [InlineData("Tool.Two(other: 1, value: out int a);", "built-in: int in value: out int a")]
    [InlineData("new List<Thing>().Exists(x => { x.Get(out int a); return x.Get(out int b); });", "built-in: int in out int a; built-in: int in out int b")]
    [InlineData("(Thing? a, int b) =\n(given, 1);", "built-in: int in (Thing? a, int b) =\n(given, 1); elsewhere: Thing? in (Thing? a, int b) =\n(given, 1)")]
    [InlineData("(Tool.Map[\"a\"], int b) = (given, 1);", "built-in: int in (Tool.Map[\"a\"], int b) = (given, 1)")]
    public void TheTypeIsMarkedAndItsOwnCodeCounts(string code, string expected)
    {
        Assert.Equal(expected, Told("var var var", code));
    }

    /// <summary>
    /// "var" would give the variable of a loop another type. A "scoped" one is left alone in both directions.
    /// </summary>
    /// <param name="code">The loop.</param>
    [Theory]
    [InlineData("foreach(long a in numbers) { }")]
    [InlineData("foreach(int? a in numbers) { }")]
    [InlineData("foreach(string a in new object[1]) { }")]
    [InlineData("foreach(Thing a in new ArrayList()) { }")]
    [InlineData("foreach(object a in Tool.Dynamics) { }")]
    [InlineData("foreach(int a in Tool.Dynamic) { }")]
    [InlineData("foreach((int p, Thing q) a in Tool.Named) { }")]
    [InlineData("foreach(scoped Span<int> a in new Spans()) { }")]
    [InlineData("foreach(scoped var a in new Spans()) { }")]
    public void ALoopThatConvertsItsElementsStays(string code)
    {
        Assert.Equal("", Told("var var var", code));
        Assert.Equal("", Told("type type type", code));
    }

    /// <summary>
    /// Without the written type the call would be ambiguous, find no type argument, be one of another method or give the
    /// variable another type. The file shows that, so nothing is said.
    /// </summary>
    /// <param name="code">The statement.</param>
    [Theory]
    [InlineData("Tool.Over(out int a);")]
    [InlineData("given.Take(out int a);")]
    [InlineData("given?.Next?.Take(out int a);")]
    [InlineData("Tool.Fill(out Thing a);")]
    [InlineData("Tool.Like(1, out long a);")]
    [InlineData("Tool.Any(out object a);")]
    [InlineData("Tool.Tuple(out (int p, Thing q) a);")]
    [InlineData("Tool.Two(out int a, a = 1);")]
    [InlineData("Tool.Dynamic.Find(out int a);")]
    [InlineData("Tool.Pick(x => x.Get(out int a));")]
    [InlineData("Either made = new(out int a);")]
    public void AnArgumentThatDecidesTheCallStays(string code)
    {
        Assert.Equal("", Told("var var var", code));
    }

    /// <summary>
    /// The call around an "out" variable is found and stays the same wherever it stands.
    /// </summary>
    /// <param name="code">The statement, or after "%" the member.</param>
    [Theory]
    [InlineData("given.Get(out int a);")]
    [InlineData("given?.Next?.Get(out int a);")]
    [InlineData("given?.Next.Get(out int a);")]
    [InlineData("Get(out int a);")]
    [InlineData("base.Get(out int a);")]
    [InlineData("new Wide().Own(out int a);")]
    [InlineData("Tool.Like(1, out int a);")]
    [InlineData("Tool.Like(given.Get(out int a) ? 1 : 2, out _);")]
    [InlineData("flag = new Thing(out int a) == null;")]
    [InlineData("parser(\"1\", out int a);")]
    [InlineData("bool Local(out int v) { v = 1; return true; } Local(out int a);")]
    [InlineData("if(flag && int.TryParse(\"1\", out int a) && a > 0) { }")]
    [InlineData("switch(1) { case 1 when given.Get(out int a): break; }")]
    [InlineData("new List<Thing>().Exists(x => x.Get(out int a));")]
    [InlineData("flag = (from x in new Thing[1] where x.Get(out int a) select x).Any();")]
    [InlineData("%int _field = int.TryParse(\"1\", out int a) ? a : 0;")]
    [InlineData("%int Number { get; } = int.TryParse(\"1\", out int a) ? a : 0;")]
    [InlineData("%int Number => int.TryParse(\"1\", out int a) ? a : 0;")]
    [InlineData("%Case() : base(out int a) { }")]
    [InlineData("%} public class Based() : Thing(out int a) {")]
    [InlineData("%void Other<T>(T one) where T : Thing { one.Get(out int a); }")]
    [InlineData("Tool.Make(new(out int a));")]
    [InlineData("var made = Thing.Create(); made = new(out int a);")]
    [InlineData("var all = new Thing[1]; all[0] = new(out int a);")]
    [InlineData("Tool.Map[\"a\"] = new(out int a);")]
    [InlineData("%Thing _made = new(out int a);")]
    [InlineData("%Thing Made() => new(out int a);")]
    [InlineData("%IEnumerable<Thing> Made() { yield return new(out int a); }")]
    [InlineData("%IEnumerable<Thing> Made(int one) { yield return one switch { 1 => (new(out int a)), _ => null }; }")]
    public void AnArgumentThatDecidesNothingIsTold(string code)
    {
        Assert.Equal("built-in: int in out int a", Told("var var var", code));
    }

    /// <summary>
    /// Both forms of a call compile and give the variable the same type, and still can be calls of two methods: a written type
    /// gives a generic method the type argument that "var" does not. Neither form is then asked for, and nothing is missing.
    /// </summary>
    /// <param name="code">The statement, with "#" for the type.</param>
    /// <param name="inferred">The methods called with "var", from the outside in.</param>
    /// <param name="written">The methods called with "int".</param>
    [Theory]
    [InlineData("store.Save(\"item\", out # a);", "Store.Save(object, out int)", "Store.Save<int>(string, out int)")]
    [InlineData("Save(\"item\", out # a);", "Store.Save(object, out int)", "Store.Save<int>(string, out int)")]
    [InlineData("store?.Next?.Save(\"item\", out # a);", "Store.Save(object, out int)", "Store.Save<int>(string, out int)")]
    [InlineData("if(store.Save(\"item\", out # a) && a > 0) { }", "Store.Save(object, out int)", "Store.Save<int>(string, out int)")]
    [InlineData("store.Find(\"item\", x => x.Get(out # a));", "Store.Find(object, Func<Keeper, bool>) Keeper.Get(out int)", "Store.Find(string, Func<Finder, bool>) Finder.Get<int>(out int)")]
    [InlineData("store.Two(\"item\", out int b, out # a);", "Store.Two(object, out int, out int)", "Store.Two<int, int>(string, out int, out int)")]
    [InlineData("store.Save(1, out # a);", "Store.Save(object, out int)", "Store.Save(object, out int)")]
    [InlineData("store.Save<int>(\"item\", out # a);", "Store.Save<int>(string, out int)", "Store.Save<int>(string, out int)")]
    [InlineData("store.Hold(\"item\", out # a);", "Store.Hold(object, out int)", "Store.Hold(object, out int)")]
    [InlineData("Maker made = new(1, out # a);", "Maker.Maker(object, out int)", "Maker.Maker(object, out int)")]
    [InlineData("store?.Next?.Fill(\"item\", out # a);", "Store.Fill<string>(string, out int)", "Store.Fill<string>(string, out int)")]
    public void ACallOfAnotherMethodIsNeverAskedFor(string code, string inferred, string written)
    {
        var withVar = Overloaded(code.Replace("#", "var", StringComparison.Ordinal));
        var withType = Overloaded(code.Replace("#", "int", StringComparison.Ordinal));
        var isSame = string.CompareOrdinal(inferred, written) == 0;

        Assert.Equal(inferred + ": int", CallsIn(withVar));
        Assert.Equal(written + ": int", CallsIn(withType));

        Assert.Equal(isSame ? "built-in: var in out var a" : "", FoundAmong(Options("type off off"), new SyntaxTree[] { withVar }));
        Assert.Equal(isSame ? "built-in: int in out int a" : "", FoundAmong(Options("var off off"), new SyntaxTree[] { withType }));
    }

    /// <summary>
    /// One of the two written types is enough to find the type argument, so only one can go. The next review sees that the
    /// other has to stay. The same goes for all the variables in a lambda, when what they are written with decides, alone or
    /// together, which method the lambda is given to. What is told is in brackets.
    /// </summary>
    [Fact]
    public void VariablesAreNotAllToldWhenTheCallNeedsOne()
    {
        Assert.Equal("built-in: int in out int a", Told("var var var", "Tool.Both(out int a, out int b);"));
        Assert.Equal("", Told("var var var", "Tool.Both(out var a, out int b);"));
        Assert.Equal("built-in: int in out int a; built-in: int in out int b", Told("var var var", "Tool.Both<int>(out int a, out int b);"));

        // "List<int>" can only go once the other type is there
        Assert.Equal("built-in: var in out var a", Told("type off var", "Tool.Pairs(out var a, out List<int> b);"));

        // each type alone leaves the calls as they are, but not the two together
        var kept = "Store.Find(object, Func<Keeper, bool>) Keeper.Get(out int) Keeper.Get(out int): int";
        var other = "Store.Find(string, Func<Finder, bool>) Finder.Get<int>(out int) Finder.Get<int>(out int): int";

        AssertOneGoes("store.Two(\"item\", [out # a], out # b);", "var", "Store.Two(object, out int, out int): int", "Store.Two<int, int>(string, out int, out int): int");
        AssertOneGoes("store.Find(\"item\", x => x.Get([out # a]) && x.Get(out # b));", "var", kept, other);
        AssertOneGoes("store.Find(\"item\", x => { x.Get([out # a]); if(store == null) { return true; } return x.Get(out # b); });", "var", kept, other);
        AssertOneGoes("store.Seek(\"item\", x => { x.Get([out # a]); return x.Get(out # b); });", "int", kept.Replace("Find", "Seek", StringComparison.Ordinal), "Store.Seek(string, Func<Reader, bool>) Reader.Get(out long) Reader.Get(out long): long");
        AssertOneGoes("store.Either(\"item\", x => x.Get([out # a]), y => y.Get(out # b));", "var", "Store.Either(object, Func<Keeper, bool>, Func<Keeper, bool>) Keeper.Get(out int) Keeper.Get(out int): int", "Store.Either(string, Func<Finder, bool>, Func<Finder, bool>) Finder.Get<int>(out int) Finder.Get<int>(out int): int");
        AssertOneGoes("store.Pick(\"item\", [out # a], x => x.Get(out # b));", "var", "Store.Pick(object, out int, Func<Keeper, bool>) Keeper.Get(out int): int", "Store.Pick<int>(string, out int, Func<Finder, bool>) Finder.Get<int>(out int): int");

        // the other calls in the lambda decide nothing, so they are still told
        AssertAllGo("store.Each(x => x.Get([out # a]) && x.Get([out # b]));", "var", "int");
        AssertAllGo("store.Each(x => x.Get([out # a]) && x.Get([out # b]));", "int", "var");
        AssertAllGo("store.Find(\"item\", x => x.Get([out # a]) && x.Get(out var kept) && store.Hold(1, [out # b]));", "var", "int");

        // a local variable, a part of a deconstruction and the variable of a loop decide with the lambda they are in
        var keeper = "Store.Find(object, Func<Keeper, bool>): int";
        var finder = "Store.Find(string, Func<Finder, bool>): string";

        AssertStays("store.Find(\"item\", x => { int a = x.Count; return true; });", "store.Find(\"item\", x => { var a = x.Count; return true; });", keeper, finder);
        AssertStays("store.Find(\"item\", x => { (int a, _) = x.Both; return true; });", "store.Find(\"item\", x => { (var a, _) = x.Both; return true; });", keeper, finder);
        AssertStays("store.Find(\"item\", x => { foreach(int a in x.All) { } return true; });", "store.Find(\"item\", x => { foreach(var a in x.All) { } return true; });", keeper, finder);

        // the other way around, a written type is one that a smaller number fits as well
        var wide = "Store.Trim(object, Func<Keeper, bool>) Store.Grow(ref int): int";
        var slim = "Store.Trim(string, Func<Slim, bool>) Store.Grow(ref int): int";

        AssertStays("store.Trim(\"item\", x => { var a = x.Count; return Grow(ref a); });", "store.Trim(\"item\", x => { int a = x.Count; return Grow(ref a); });", wide, slim);
        AssertStays("store.Trim(\"item\", x => { var (a, b) = x.Both; return Grow(ref a); });", "store.Trim(\"item\", x => { (int a, int b) = x.Both; return Grow(ref a); });", wide, slim);

        AssertOneGoes("store.Find(\"item\", x => { [# a = x.Count;] # b = x.Count; return true; });", "int", keeper, finder);
        AssertOneGoes("store.Find(\"item\", x => { [(# a, _) = x.Both]; foreach(# b in x.All) { } return true; });", "int", keeper, finder);
        AssertOneGoes("store.Seek(\"item\", x => { x.Get([out # a]); # b = x.Count; return true; });", "int", "Store.Seek(object, Func<Keeper, bool>) Keeper.Get(out int): int", "Store.Seek(string, Func<Reader, bool>) Reader.Get(out long): long");
        AssertOneGoes("store.Either(\"item\", x => { [# a = x.Count;] return true; }, y => { foreach(# b in y.All) { } return true; });", "int", "Store.Either(object, Func<Keeper, bool>, Func<Keeper, bool>): int", "Store.Either(string, Func<Finder, bool>, Func<Finder, bool>): string");
        AssertOneGoes("store.Trim(\"item\", x => { [# a = x.Count;] # b = x.Count; return Grow(ref a) && Grow(ref b); });", "var", wide.Replace(":", " Store.Grow(ref int):", StringComparison.Ordinal), slim.Replace(":", " Store.Grow(ref int):", StringComparison.Ordinal));

        AssertAllGo("store.Each(x => { [# a = x.Count;] [foreach(# b in x.All)] { } return true; });", "int", "var");
        AssertAllGo("store.Each(x => { [(# a, _) = x.Both]; [# b = x.Count;] return true; });", "var", "int");
        AssertAllGo("store.Find(\"item\", x => { int kept = x.Count; [# a = 42;] [foreach(# b in Array.Empty<int>())] { } return true; });", "int", "var");
        Assert.Equal("elsewhere: var in var (a, b) = x.Both", FoundAmong(Options("type off type"), new SyntaxTree[] { Overloaded("store.Each(x => { var (a, b) = x.Both; return true; });") }));
    }

    /// <summary>
    /// In "new(out int a)" the type can decide the constructor, alone or along with that of another variable. The compiler has
    /// the type for "var" there, and the answer is the same when the variable itself was asked for its type first.
    /// </summary>
    [Fact]
    public void AVariableInNewWithoutATypeKeepsTheConstructor()
    {
        AssertStays("Maker made = new(\"item\", out int a);", "Maker made = new(\"item\", out var a);", "Maker.Maker(object, out int): int", "Maker.Maker(string, out long): long");

        // the other type still tells the two constructors apart
        Assert.Equal("built-in: int in out int a", Told("var var var", "Twin made = new(out int a, out int b);"));
        Assert.Equal("", Told("var var var", "Twin made = new(out var a, out int b);"));

        // the same where "yield return" gives the type to a part of an expression
        AssertStays("System.Collections.Generic.IEnumerable<Maker> Made() { yield return store == null ? new(\"item\", out int a) : null; }", "System.Collections.Generic.IEnumerable<Maker> Made() { yield return store == null ? new(\"item\", out var a) : null; }", "Maker.Maker(object, out int): int", "Maker.Maker(string, out long): long");
        Assert.Equal("built-in: int in out int a", Told("var var var", "%IEnumerable<Twin> Made(bool flag) { yield return flag ? new(out int a, out int b) : null; }"));
        Assert.Equal("", Told("var var var", "%IEnumerable<Twin> Made(bool flag) { yield return flag ? new(out var a, out int b) : null; }"));

        // the same where a loop or a delegate is declared with the type
        AssertStays("for(Maker made = store == null ? new(\"item\", out int a) : null; store == null; ) { }", "for(Maker made = store == null ? new(\"item\", out var a) : null; store == null; ) { }", "Maker.Maker(object, out int): int", "Maker.Maker(string, out long): long");
        AssertStays("Func<Maker> make = () => { return new(\"item\", out int a); };", "Func<Maker> make = () => { return new(\"item\", out var a); };", "Maker.Maker(object, out int): int", "Maker.Maker(string, out long): long");
        Assert.Equal("built-in: int in out int a", Told("var var var", "for(Twin made = flag ? new(out int a, out int b) : null; flag; ) { }"));
        Assert.Equal("", Told("var var var", "for(Twin made = flag ? new(out var a, out int b) : null; flag; ) { }"));
        Assert.Equal("built-in: int in out int a", Told("var var var", "Func<Twin> make = null; make = () => { return new(out int a, out int b); };"));
        Assert.Equal("", Told("var var var", "Func<Twin> make = null; make = () => { return new(out var a, out int b); };"));

        var tree = Sample("Thing made = new(out var a);");
        var model = Compiled(tree).GetSemanticModel(tree);
        var options = Options("type off off");

        foreach(var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes())
        {
            // only asked, as what the compiler answers before the statement is bound does not matter
            if(node is SingleVariableDesignationSyntax)
                Assert.NotNull(((ILocalSymbol)model.GetDeclaredSymbol(node, TestContext.Current.CancellationToken)).Type);
        }

        var result = VariableTypeChecks.Find(model, options);

        Assert.Single(result.MatchesOf(options.BuiltIn));
        Assert.False(result.MissingBinding);
    }

    /// <summary>
    /// A lambda can also decide between indexers. One that another lambda returns decides with that lambda, whatever
    /// statements are around the "return". Following the advice would change the type of "a" and what is called.
    /// </summary>
    /// <param name="code">The statement, with "#" for the type.</param>
    /// <param name="chosen">What is called with the type written, with "{0}" and "{1}" for the types that "var" changes.</param>
    [Theory]
    [InlineData("_ = store[\"item\", x => { # a = x.Count; return true; }];", "Store.this[{0}, Func<{1}, bool>]")]
    [InlineData("_ = store?[\"item\", x => { # a = x.Count; return true; }];", "Store.this[{0}, Func<{1}, bool>]")]
    [InlineData("_ = store?.Next[\"item\", x => { # a = x.Count; return true; }];", "Store.this[{0}, Func<{1}, bool>]")]
    [InlineData("store[\"item\", x => { # a = x.Count; return true; }] = true;", "Store.this[{0}, Func<{1}, bool>]")]
    [InlineData("if(store[\"item\", x => { foreach(# a in x.All) { } return true; }]) { }", "Store.this[{0}, Func<{1}, bool>]")]
    [InlineData("store.Late(\"item\", () => { return x => { # a = x.Count; return true; }; });", "Store.Late({0}, Func<Func<{1}, bool>>)")]
    [InlineData("store.Late(\"item\", () => { return x => { (# a, _) = x.Both; return true; }; });", "Store.Late({0}, Func<Func<{1}, bool>>)")]
    [InlineData("store.Late(\"item\", () => { if(store == null) { return x => { # a = x.Count; return true; }; } return y => true; });", "Store.Late({0}, Func<Func<{1}, bool>>)")]
    [InlineData("store.Late(\"item\", delegate { return x => { # a = x.Count; return true; }; });", "Store.Late({0}, Func<Func<{1}, bool>>)")]
    public void ALambdaForAnIndexerOrFromAReturnDecidesToo(string code, string chosen)
    {
        var kept = Filled(chosen, "object", "Keeper") + ": int";
        var other = Filled(chosen, "string", "Finder") + ": string";

        AssertStays(code.Replace("#", "int", StringComparison.Ordinal), code.Replace("#", "var", StringComparison.Ordinal), kept, other);
    }

    /// <summary>
    /// Variables in such lambdas are still told when the same is called without their types. Two that decide together are
    /// not both told.
    /// </summary>
    [Fact]
    public void VariablesInSuchLambdasAreToldWhileTheChoiceStays()
    {
        // a number is no text, so nothing else fits
        AssertAllGo("store.Late(1, () => { return x => { [# a = x.Count;] [# b = x.Count;] return true; }; });", "int", "var");
        AssertAllGo("store.Late(1, () => { return x => { [# a = x.Count;] [# b = x.Count;] return true; }; });", "var", "int");

        // these return to a local function, or go to a variable, and have their type from there
        AssertAllGo("store.Late(\"item\", () => { return Make(); Func<Keeper, bool> Make() { return x => { [# a = x.Count;] [# b = x.Count;] return true; }; } });", "int", "var");
        AssertAllGo("store.Late(\"item\", () => { Func<Keeper, bool> made = x => { [# a = x.Count;] [# b = x.Count;] return true; }; return made; });", "int", "var");

        AssertOneGoes("store.Late(\"item\", () => { return x => { [# a = x.Count;] # b = x.Count; return true; }; });", "int", "Store.Late(object, Func<Func<Keeper, bool>>): int", "Store.Late(string, Func<Func<Finder, bool>>): string");

        var told = "built-in: int in int a = x.Count;";
        var safe = "_ = store[1, x => { int a = x.Count; return true; }];";
        var kept = "Store.this[object, Func<Keeper, bool>]: int";

        Assert.Equal(kept, CallsIn(Overloaded(safe)));
        Assert.Equal(kept, CallsIn(Overloaded(safe.Replace("int a", "var a", StringComparison.Ordinal))));
        Assert.Equal(told, FoundAmong(Options("var off off"), new SyntaxTree[] { Overloaded(safe) }));

        var both = "_ = store[\"item\", x => { int a = x.Count; return true; }, y => { int b = y.Count; return true; }];";
        var one = both.Replace("int a", "var a", StringComparison.Ordinal);

        kept = "Store.this[object, Func<Keeper, bool>, Func<Keeper, bool>]: int";

        Assert.Equal(kept, CallsIn(Overloaded(both)));
        Assert.Equal(kept, CallsIn(Overloaded(one)));
        Assert.Equal("Store.this[string, Func<Finder, bool>, Func<Finder, bool>]: string", CallsIn(Overloaded(one.Replace("int b", "var b", StringComparison.Ordinal))));
        Assert.Equal(told, FoundAmong(Options("var off off"), new SyntaxTree[] { Overloaded(both) }));
        Assert.Equal("", FoundAmong(Options("var off off"), new SyntaxTree[] { Overloaded(one) }));
    }

    /// <summary>
    /// Each part of a deconstruction is judged by what it gets, whatever the others do.
    /// </summary>
    /// <param name="code">The deconstruction, without its ";".</param>
    /// <param name="told">The preferences and types told.</param>
    [Theory]
    [InlineData("(long a, int b) = (1, 2)", "built-in: int")]
    [InlineData("(int? a, int b) = (1, 2)", "built-in: int")]
    [InlineData("(int a, string b) = (1, null)", "built-in: int")]
    [InlineData("(int a, Thing b) = (1, new())", "built-in: int")]
    [InlineData("(int a, Func<int> b) = (1, () => 1)", "built-in: int")]
    [InlineData("(int a, object b) = new Loose()", "built-in: int")]
    [InlineData("(int a, object b) = new Pair()", "built-in: int")]
    [InlineData("(int a, int b) = (b = 1, 2)", "built-in: int")]
    [InlineData("(Thing Thing, int b) = (Thing.Create(), 1)", "built-in: int")]
    [InlineData("(int a, (Thing b, long c)) = (1, (given, 2))", "built-in: int; elsewhere: Thing")]
    public void OnlyThePartsThatKeepTheirTypeAreTold(string code, string told)
    {
        Assert.Equal(told.Replace(";", " in " + code + ";", StringComparison.Ordinal) + " in " + code, Told("var var var", code + ";"));
    }

    /// <summary>
    /// "var (a, b)" is told once and never by the preference for built-in types, and only when all its variables can be
    /// written with a type. A "var" of its own needs that for its own variable alone.
    /// </summary>
    /// <param name="preferences">The preferences.</param>
    /// <param name="code">The statement.</param>
    /// <param name="expected">What is told.</param>
    [Theory]
    [InlineData("type type type", "var (a, b) = (1, \"a\");", "elsewhere: var in var (a, b) = (1, \"a\")")]
    [InlineData("type type var", "var (a, b) = (1, \"a\");", "")]
    [InlineData("type type type", "var (a, (b, _)) = (1, (given, new { X = 1 }));", "elsewhere: var in var (a, (b, _)) = (1, (given, new { X = 1 }))")]
    [InlineData("type type type", "foreach(var (a, b) in Tool.Map) { }", "elsewhere: var in foreach(var (a, b) in Tool.Map)")]
    [InlineData("type type type", "(int a, var (b, c)) = (1, (2, 3));", "elsewhere: var in (int a, var (b, c)) = (1, (2, 3))")]
    [InlineData("type type type", "var (a, b) = (1, new { X = 1 });", "")]
    [InlineData("type type type", "var (a, (b, c)) = (1, (new { X = 1 }, 2));", "")]
    [InlineData("type type type", "(var a, var b) = (1, new { X = 1 });", "built-in: var in (var a, var b) = (1, new { X = 1 })")]
    [InlineData("type type type", "foreach(var a in new[] { new { X = 1 } }) { }", "")]
    [InlineData("type type type", "Tool.ListOf(new { X = 1 }, out var a);", "")]
    [InlineData("type type type", "unsafe { delegate*<out int, void> call = null; call(out var a); }", "built-in: var in out var a")]
    [InlineData("type type type", "%} public class Based() : Thing(out var a) {", "built-in: var in out var a")]
    public void AVarIsToldWhenItsTypesCanBeWritten(string preferences, string code, string expected)
    {
        Assert.Equal(expected, Told(preferences, code));
    }

    /// <summary>
    /// What is in another file leaves a type or the method of a call open. The compiler then gives the types of the methods it
    /// sees, also to the variables that others get theirs from. That is said once, only where a preference that can decide
    /// asks for the change.
    /// </summary>
    /// <remarks>
    /// A local declaration that gets its value from an "out" variable, a deconstruction or a pattern is only judged when the
    /// call behind that is known, also with other variables in between. Without the other file "x" looks like an Amount. It is
    /// an int, which becomes an Amount only because "y" is written as one. A type that does not rest on the call stays certain,
    /// and the variable of a pattern is never told itself.
    /// </remarks>
    /// <param name="preferences">The preferences.</param>
    /// <param name="code">The statement.</param>
    /// <param name="alone">What is told without the other file.</param>
    /// <param name="complete">What is told with it.</param>
    [Theory]
    [InlineData("off off var", "foreach(Thing a in sibling.Things) { }", "?", "elsewhere: Thing in foreach(Thing a in sibling.Things)")]
    [InlineData("var off off", "foreach(Thing a in sibling.Things) { }", "", "")]
    [InlineData("off off type", "foreach(var a in sibling.Things) { }", "?", "elsewhere: var in foreach(var a in sibling.Things)")]
    [InlineData("off off var", "foreach(Thing a in new List<Sibling>()) { }", "", "")]
    [InlineData("off off var", "foreach(Thing a in Open.Many(sibling.Value)) { }", "?", "")]
    [InlineData("type off off", "foreach(var a in Open.Many(sibling.Value)) { }", "?", "built-in: var in foreach(var a in Open.Many(sibling.Value))")]
    [InlineData("off off var", "Open.Fill(sibling.Value, out var x); foreach(Thing a in new[] { x }) { }", "?", "")]
    [InlineData("off off var", "var (x, _) = (Open.Many(sibling.Value), 1); foreach(Thing a in x) { }", "?", "")]
    [InlineData("off off var", "Open.Fill(sibling.Value, out var x); foreach(Thing a in new Thing[1].Where(t => t == x)) { }", "elsewhere: Thing in foreach(Thing a in new Thing[1].Where(t => t == x))", "elsewhere: Thing in foreach(Thing a in new Thing[1].Where(t => t == x))")]
    [InlineData("var off off", "sibling.Get(out int a);", "?", "built-in: int in out int a")]
    [InlineData("type off off", "sibling.Get(out var a);", "?", "built-in: var in out var a")]
    [InlineData("var off off", "sibling.Get(out var a);", "", "")]
    [InlineData("var off off", "Tool.Two(out int a, sibling.Value);", "?", "built-in: int in out int a")]
    [InlineData("off off var", "Tool.Like(sibling, out Sibling a);", "?", "elsewhere: Sibling in out Sibling a")]
    [InlineData("var off off", "new Open().Get(out int a);", "?", "")]
    [InlineData("var off off", "(int a, Thing b) = sibling;", "?", "built-in: int in (int a, Thing b) = sibling")]
    [InlineData("type off off", "(var a, var b) = sibling;", "?", "built-in: var in (var a, var b) = sibling")]
    [InlineData("off off type", "var (a, b) = sibling;", "?", "elsewhere: var in var (a, b) = sibling")]
    [InlineData("off off type", "(var a, var b) = (given, Open.Of(sibling.Value));", "elsewhere: var in (var a, var b) = (given, Open.Of(sibling.Value))?", "elsewhere: var in (var a, var b) = (given, Open.Of(sibling.Value))")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Amount y = x;", "?", "")]
    [InlineData("var var var", "var (x, n) = Open.Both(sibling.Value); Amount y = x;", "?", "")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Amount y = x; Amount z = x;", "?", "")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); var a = x; ref var b = ref a; Amount y = b;", "?", "")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Tool.Like(x, out var a); Amount y = a;", "?", "")]
    [InlineData("var var var", "Open.Fill(sibling.Value, out var x); object y = x;", "?", "built-in: object in object y = x;")]
    [InlineData("off var var", "Open.Fill(sibling.Value, out var x); object y = x;", "", "")]
    [InlineData("type type type", "Open.Read(sibling.Value, out var x); var y = x;", "?", "built-in: var in out var x; built-in: var in var y = x;")]
    [InlineData("type type off", "var (x, n) = Open.Both(sibling.Value); var a = x; var y = a;", "?", "built-in: var in var a = x;; built-in: var in var y = a;")]
    [InlineData("off type off", "Open.Read(sibling.Value, out var x); var y = x.ToString();", "?", "")]
    [InlineData("off type off", "Open.Read(sibling.Value, out var x); var y = x;", "", "")]
    [InlineData("var var var", "Open.Read(\"key\", out var x); Amount y = x;", "elsewhere: Amount in Amount y = x;", "elsewhere: Amount in Amount y = x;")]
    [InlineData("type type off", "var (x, n) = Open.Both(\"key\"); var y = n;", "built-in: var in var y = n;", "built-in: var in var y = n;")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Amount y = (Amount)x;", "apparent: Amount in Amount y = (Amount)x;", "apparent: Amount in Amount y = (Amount)x;")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Amount a = x; Amount y = a;", "elsewhere: Amount in Amount y = a;?", "elsewhere: Amount in Amount y = a;")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); string y = nameof(x);", "built-in: string in string y = nameof(x);", "built-in: string in string y = nameof(x);")]
    [InlineData("var var var", "Open.Read(sibling.Value, out var x); Thing y = x is Amount ? given : given.Next;", "elsewhere: Thing in Thing y = x is Amount ? given : given.Next;", "elsewhere: Thing in Thing y = x is Amount ? given : given.Next;")]
    [InlineData("var var var", "var (x, n) = (Open.Of(sibling.Value), 1); int y = n;", "built-in: int in int y = n;", "built-in: int in int y = n;")]
    [InlineData("var var var", "if(Open.One(sibling.Value) is var x) { Amount y = x; }", "?", "")]
    [InlineData("var var var", "switch(Open.One(sibling.Value)) { case var x: Amount y = x; break; }", "?", "")]
    [InlineData("var var var", "_ = Open.One(sibling.Value) switch { var x => new Func<bool>(() => { Amount y = x; return true; }) };", "?", "")]
    [InlineData("type off off", "if(Open.One(sibling.Value) is var x) { var y = x; }", "?", "built-in: var in var y = x;")]
    [InlineData("type off off", "switch(Open.One(sibling.Value)) { case var x: var y = x; break; }", "?", "built-in: var in var y = x;")]
    [InlineData("var var var", "if(Open.One(sibling.Value) is not { } x) { return; } Amount y = x;", "?", "")]
    [InlineData("var var var", "if(Open.Both(sibling.Value) is var (x, _)) { Amount y = x; }", "?", "")]
    [InlineData("var var var", "if(Open.Many(sibling.Value) is [var x, ..]) { Thing y = x; }", "?", "")]
    [InlineData("var var var", "if((Open.One(sibling.Value), given) is (var x, var n)) { Thing y = n; }", "elsewhere: Thing in Thing y = n;", "elsewhere: Thing in Thing y = n;")]
    [InlineData("var var var", "if(Open.Of(sibling.Value) is Thing x) { Thing y = x; }", "elsewhere: Thing in Thing y = x;", "elsewhere: Thing in Thing y = x;")]
    [InlineData("var var var", "if(Open.Of(sibling.Value) is Thing { Next: var x }) { Thing y = x; }", "elsewhere: Thing in Thing y = x;", "elsewhere: Thing in Thing y = x;")]
    [InlineData("var var var", "if(Open.Of(sibling.Value) is Thing and var x) { Thing y = x; }", "elsewhere: Thing in Thing y = x;", "elsewhere: Thing in Thing y = x;")]
    [InlineData("var var var", "if(Open.One(\"key\") is var x) { Amount y = x; }", "elsewhere: Amount in Amount y = x;", "elsewhere: Amount in Amount y = x;")]
    [InlineData("type type type", "switch(Open.One(\"key\")) { case var x: var y = x; break; }", "elsewhere: var in var y = x;", "elsewhere: var in var y = x;")]
    [InlineData("type type type", "if(Open.One(sibling.Value) is var x) { }", "", "")]
    [InlineData("type off off", "Open.Note(\"key\", out var a);", "?", "")]
    [InlineData("type off off", "Open.Note((object)\"key\", out var a);", "built-in: var in out var a", "built-in: var in out var a")]
    [InlineData("var off off", "Sibling made = new(out int a);", "?", "built-in: int in out int a")]
    [InlineData("type off off", "Sibling made = new(out var a);", "?", "built-in: var in out var a")]
    [InlineData("var off off", "var made = sibling.Things; made[0] = new(out int a);", "?", "built-in: int in out int a")]
    [InlineData("var off off", "Open.Make(sibling.Value, new(out int a));", "?", "")]
    [InlineData("type off off", "Open.Make(\"key\", new(out var a));", "?", "?")]
    public void WhatIsNotKnownIsSaidWhereItMatters(string preferences, string code, string alone, string complete)
    {
        Assert.Equal(alone, Told(preferences, code));
        Assert.Equal(complete, FoundWith(preferences, code, SiblingFile));
    }

    /// <summary>
    /// Another file can add a method to a partial type, and an extension to any type, that would fit as well once the written
    /// type is gone. Once it is written only a generic method can fit as well, which on the same type is no better than one
    /// that takes the arguments just as they are.
    /// </summary>
    /// <param name="call">The call, with "#" for the type.</param>
    /// <param name="isOpen">Whether another file can add to what it chooses from.</param>
    /// <param name="isBeaten">Whether what it adds can also be chosen once the type is written.</param>
    [Theory]
    [InlineData("new Open(out # a);", true, false)]
    [InlineData("Open made = new(out # a);", true, false)]
    [InlineData("new Open().Get(out # a);", true, false)]
    [InlineData("new Wide().Get(out # a);", true, false)]
    [InlineData("new Wide().Own(out # a);", false, false)]
    [InlineData("given.Read(out # a);", true, true)]
    [InlineData("_ = given[new(out # a)];", true, true)]
    [InlineData("Ext.Read(given, out # a);", false, false)]
    [InlineData("given.Get(out # a);", false, false)]
    public void ACallThatAnotherFileCanChangeStays(string call, bool isOpen, bool isBeaten)
    {
        Assert.Equal(isOpen ? "?" : "built-in: int in out int a", Told("var off off", call.Replace("#", "int", StringComparison.Ordinal)));
        Assert.Equal("", Told("type off var", call.Replace("#", "int", StringComparison.Ordinal)));
        Assert.Equal(isBeaten ? "?" : "built-in: var in out var a", Told("type off off", call.Replace("#", "var", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Where a type is named "var", the word stands for it and neither form can change into the other. A type that is private
    /// elsewhere cannot be written; only code with an error of its own, kept apart here, can hand one out.
    /// </summary>
    [Fact]
    public void ATypeThatCannotBeWrittenHereIsNotAskedFor()
    {
        var code = "foreach(int a in numbers) { } Tool.Number(out int b); (int c, int d) = (1, 2); foreach(var e in new var[1]) { } var (f, g) = (1, 2);";

        Assert.Equal("", FoundWith("var var var", code, "public class var { }"));
        Assert.Equal("", FoundWith("type type type", code, "public class var { }"));

        var holder = "public class Holder { private class Hidden { } public static void Hide(out Hidden value) { value = null; } }";

        Assert.Equal("", FoundWith("type type type", "Holder.Hide(out var a);", holder));
    }

    /// <summary>
    /// Compiles a call with a variable "a" that decides it alone, and with that variable changed. It is told in neither form.
    /// </summary>
    /// <param name="written">The statement.</param>
    /// <param name="changed">The statement with the variable changed.</param>
    /// <param name="kept">The methods called, and the type of "a".</param>
    /// <param name="other">The methods and the type once it is changed.</param>
    private static void AssertStays(string written, string changed, string kept, string other)
    {
        var tree = Overloaded(written);

        Assert.Equal(kept, CallsIn(tree));
        Assert.Equal(other, CallsIn(Overloaded(changed)));

        Assert.Equal("", FoundAmong(Options("var off var"), new SyntaxTree[] { tree }));
        Assert.Equal("", FoundAmong(Options("type off type"), new SyntaxTree[] { tree }));
    }

    /// <summary>
    /// Compiles the four forms of a call with two variables of which either can be changed, but not both. Only the first is
    /// told, none once one is changed, and with what is told changed the compiler still chooses the same methods.
    /// </summary>
    /// <param name="code">The statement, with "#" for the types of "a" and "b", and what is told in brackets.</param>
    /// <param name="start">What is written: "var" or "int".</param>
    /// <param name="kept">The methods called, and the type of "a", unless both are changed.</param>
    /// <param name="other">The methods and the type once both are.</param>
    private static void AssertOneGoes(string code, string start, string kept, string other)
    {
        var isVar = string.CompareOrdinal(start, "var") == 0;
        var changed = isVar ? "int" : "var";
        var options = Options(isVar ? "type off off" : "var off off");
        var both = Pair(code, start, start);
        var first = Pair(code, changed, start);
        var second = Pair(code, start, changed);

        Assert.Equal(kept, CallsIn(both));
        Assert.Equal(kept, CallsIn(first));
        Assert.Equal(kept, CallsIn(second));
        Assert.Equal(other, CallsIn(Pair(code, changed, changed)));

        Assert.Equal(ToldIn(code, start), FoundAmong(options, new SyntaxTree[] { both }));
        Assert.Equal("", FoundAmong(options, new SyntaxTree[] { first }));
        Assert.Equal("", FoundAmong(options, new SyntaxTree[] { second }));
    }

    // two variables that are both told, and the calls with both changed
    private static void AssertAllGo(string code, string start, string changed)
    {
        var both = Pair(code, start, start);
        var options = Options(start.AsSpan().SequenceEqual("var") ? "type off off" : "var off off");

        Assert.Equal(ToldIn(code, start), FoundAmong(options, new SyntaxTree[] { both }));
        Assert.Equal(CallsIn(both), CallsIn(Pair(code, changed, changed)));
    }

    private static SyntaxTree Pair(string code, string first, string second)
    {
        var written = code.Replace("# a", first + " a", StringComparison.Ordinal).Replace("# b", second + " b", StringComparison.Ordinal);

        return Overloaded(written.Replace("[", "", StringComparison.Ordinal).Replace("]", "", StringComparison.Ordinal));
    }

    private static SyntaxTree Overloaded(string code)
    {
        return Parsed(Overloads + code + "\n}\n}\n");
    }

    // the parts of a sample in brackets, as they are told
    private static string ToldIn(string code, string start)
    {
        var places = new List<string>();
        var rest = code.AsSpan();

        while(rest.IndexOf('[') >= 0)
        {
            rest = rest.Slice(rest.IndexOf('[') + 1);
            places.Add("built-in: " + start + " in " + rest.Slice(0, rest.IndexOf(']')).ToString().Replace("#", start, StringComparison.Ordinal));
        }

        return string.Join("; ", places);
    }

    private static string Filled(string preferences, string decides, string others)
    {
        return preferences.Replace("{0}", decides, StringComparison.Ordinal).Replace("{1}", others, StringComparison.Ordinal);
    }

    private static string Told(string preferences, string code)
    {
        return FoundAmong(Options(preferences), new SyntaxTree[] { Sample(code) });
    }

    private static string FoundWith(string preferences, string code, string otherFile)
    {
        return FoundAmong(Options(preferences), new SyntaxTree[] { Sample(code), Parsed(otherFile) });
    }

    private static SyntaxTree Sample(string code)
    {
        if(code.StartsWith('%'))
            return Parsed(Members + code.AsSpan(1).ToString() + "\n}\n");

        return Parsed(Members + "async Task Run(Thing given, Sibling sibling, int[] numbers, bool flag, Parser parser)\n{\n" + code + "\n}\n}\npublic delegate bool Parser(string text, out int value);\n");
    }

    internal static SyntaxTree Parsed(string source)
    {
        return CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);
    }

    // for built-in types, for apparent types and for the rest: "var", "type" or "off"
    internal static VariableOptions Options(string preferences)
    {
        var rest = preferences.AsSpan();
        var builtIn = rest.Slice(0, rest.IndexOf(' '));

        rest = rest.Slice(builtIn.Length + 1);
        var apparent = rest.Slice(0, rest.IndexOf(' '));

        return new VariableOptions
        {
            BuiltIn = Option(builtIn),
            Apparent = Option(apparent),
            Elsewhere = Option(rest.Slice(apparent.Length + 1)),
            PreferBuiltInVar = builtIn.SequenceEqual("var")
        };
    }

    private static StyleOption Option(ReadOnlySpan<char> word)
    {
        if(word.SequenceEqual("off"))
            return null;

        var isVar = word.SequenceEqual("var");

        return new StyleOption { Id = isVar ? "IDE0007" : "IDE0008", Choice = isVar ? StylePreference.ImplicitType : StylePreference.ExplicitType };
    }

    // looks at the first file, with the others in the same compilation
    internal static string FoundAmong(VariableOptions options, SyntaxTree[] trees)
    {
        var tree = trees[0];
        var model = Compiled(trees).GetSemanticModel(tree);
        var result = VariableTypeChecks.Find(model, options);
        var places = new List<string>();

        AddPlaces(places, "built-in", tree, result.MatchesOf(options.BuiltIn));
        AddPlaces(places, "apparent", tree, result.MatchesOf(options.Apparent));
        AddPlaces(places, "elsewhere", tree, result.MatchesOf(options.Elsewhere));

        return string.Join("; ", places) + (result.MissingBinding ? "?" : "");
    }

    private static CSharpCompilation Compiled(params SyntaxTree[] trees)
    {
        var settings = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);

        return CSharpCompilation.Create("Sample", trees, _references, settings);
    }

    private static List<string> ErrorsOf(CSharpCompilation compilation)
    {
        var errors = new List<string>();

        foreach(var diagnostic in compilation.GetDiagnostics(TestContext.Current.CancellationToken))
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
                errors.Add(diagnostic.ToString());
        }

        return errors;
    }

    // the methods, indexers and constructors chosen in the first file, without errors in any, and the type of its variable "a"
    internal static string CallsIn(params SyntaxTree[] trees)
    {
        var tree = trees[0];
        var compilation = Compiled(trees);

        Assert.Empty(ErrorsOf(compilation));

        var model = compilation.GetSemanticModel(tree);
        var calls = new List<string>();
        var type = "";

        foreach(var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes())
        {
            if(node is InvocationExpressionSyntax || node is ElementAccessExpressionSyntax || node is ElementBindingExpressionSyntax || node is ImplicitObjectCreationExpressionSyntax)
                calls.Add(model.GetSymbolInfo(node, TestContext.Current.CancellationToken).Symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat));

            if(model.GetDeclaredSymbol(node, TestContext.Current.CancellationToken) is ILocalSymbol local && string.CompareOrdinal(local.Name, "a") == 0)
                type = local.Type.ToString();
        }

        return string.Join(" ", calls) + ": " + type;
    }

    private static void AddPlaces(List<string> places, string category, SyntaxTree tree, IReadOnlyList<StyleMatch> matches)
    {
        foreach(var match in matches)
        {
            places.Add(category + ": " + CodeAt(tree, match.Location) + " in " + CodeAt(tree, match.Reach));
        }
    }

    private static string CodeAt(SyntaxTree tree, SourceSpan span)
    {
        var text = tree.GetText(TestContext.Current.CancellationToken);
        var start = text.Lines[span.StartLine - 1].Start + span.StartColumn - 1;
        var end = text.Lines[span.EndLine - 1].Start + span.EndColumn - 1;

        return text.ToString(TextSpan.FromBounds(start, end));
    }

    private static List<MetadataReference> LoadReferences()
    {
        var references = new List<MetadataReference>();

        foreach(var path in ReferenceAssemblies.Installed())
        {
            references.Add(MetadataReference.CreateFromFile(path));
        }

        return references;
    }
}