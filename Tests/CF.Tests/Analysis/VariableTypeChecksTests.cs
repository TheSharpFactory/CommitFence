using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Style;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// IDE0007 and IDE0008 for local declarations, on code the compiler binds against the installed .NET. An answer names the
/// preference that decided, the type marked and the code a change has to touch, and ends in "?" when a variable was left
/// alone because the file does not tell enough. The types named "Sibling" are in no file.
/// </summary>
public sealed class VariableTypeChecksTests
{
    private static readonly IReadOnlyList<MetadataReference> _references = LoadReferences();

    /// <summary>
    /// The members the samples use. A sample is the body of a method of Thing.
    /// </summary>
    private static string Members { get; } = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Linq;
        using System.Threading.Tasks;

        public interface IThing { }

        public class Box<T> { public static Box<T> Create() { return null; } }

        public class Gen<T> { public static Gen<string> Other() { return null; } }

        public class Gen
        {
            public static Gen<int> Fixed() { return null; }
            public static Gen<T> Of<T>(T value) { return null; }
            public static Afar.Gen<int> Far() { return null; }
            public Gen<int> Next() { return null; }
        }

        namespace Afar { public class Gen<T> { } }

        public class Half { public static Half<int> Of() { return null; } }

        public struct Spot { public Thing ToThing() { return null; } }

        public static class Ext { public static Gen<T> ToGen<T>(this T value) { return null; } }

        public class Conv
        {
            public Conv Next;
            public Func<Spot> ToSpot;
            public Thing ToThing() { return null; }
            public Thing AsThing() { return null; }
            public List<int> ToList() { return null; }
            public List<T> ToList<T>(T value) { return null; }
            public Thing[] To() { return null; }
        }

        public class Holder
        {
            private class Hidden { }
            public static Hidden Hide() { return null; }
        }

        public static class Get
        {
            public static int Number() { return 1; }
            public static dynamic Dynamic() { return 1; }
            public static object Any() { return null; }
            public static Thing Make() { return null; }
            public static List<T> ListOf<T>(T value) { return null; }
            public static (int x, Thing y) Named() { return (1, null); }
        }

        public partial class Thing : IThing
        {
            private class Inner { }
            public static Thing Empty;
            public static Thing Create() { return null; }
            public static ref Thing Place() { return ref Empty; }
            public static Thing Parse(string text) { return null; }
            public static Task<Thing> CreateAsync() { return null; }
            public static implicit operator Thing(int value) { return null; }
            public Thing ToThing() { return this; }
            public Thing this[string name] { get { return null; } }
            public static int[] Load(string text) { return null; }
            public static int[][] Rows(string text) { return null; }
            private static Inner Own() { return null; }

            public unsafe async Task Run<T>(Thing given, Conv conv, Sibling sibling, int[] numbers, bool flag) where T : new()
            {

        """;

    /// <summary>
    /// The file that is missing wherever Sibling is not known.
    /// </summary>
    private static string SiblingFile { get; } = """
        using System.Collections.Generic;

        public class Sibling { public int Value { get; } public string Text { get; } }

        public partial class Thing
        {
            public static int Parse(int value) { return value; }
            public Thing this[int index] { get { return null; } }
            public static List<int> Load(int value) { return null; }
            public static List<List<int>> Rows(int value) { return null; }
        }
        """;

    /// <summary>
    /// The first preference that fits decides in both directions, against the other two. A call names its type only after a
    /// dot, and only as a static method of that type, or of one with its name and no type arguments, or by "To" and the
    /// type's name. One on an array, a pointer or a type parameter never does.
    /// </summary>
    /// <param name="type">The type of the variable.</param>
    /// <param name="value">Its value.</param>
    /// <param name="decidedBy">The preference that decides.</param>
    [Theory]
    [InlineData("int", "1", "built-in")]
    [InlineData("Int32", "new int()", "built-in")]
    [InlineData("int?", "(int?)1", "built-in")]
    [InlineData("nint", "(nint)1", "built-in")]
    [InlineData("int[][]", "new int[1][]", "built-in")]
    [InlineData("int*", "stackalloc int[2]", "built-in")]
    [InlineData("int*", "stackalloc[] { 1 }", "built-in")]
    [InlineData("string", "given.ToString()", "built-in")]
    [InlineData("Thing", "(new Thing())", "apparent")]
    [InlineData("Thing[]", "new Thing[1]", "apparent")]
    [InlineData("T", "new T()", "apparent")]
    [InlineData("Thing", "(Thing)Get.Any()", "apparent")]
    [InlineData("Thing", "Get.Any() as Thing", "apparent")]
    [InlineData("Thing", "default(Thing)", "apparent")]
    [InlineData("Func<int>", "new Func<int>(Get.Number)", "apparent")]
    [InlineData("(Thing, Thing)", "(new Thing(), Thing.Create())", "apparent")]
    [InlineData("Thing", "Thing.Create()", "apparent")]
    [InlineData("Thing", "Create()", "elsewhere")]
    [InlineData("Thing", "this.ToThing()", "apparent")]
    [InlineData("Thing", "ToThing()", "elsewhere")]
    [InlineData("Box<int>", "Box<int>.Create()", "apparent")]
    [InlineData("Thing", "conv?.Next?.ToThing()", "apparent")]
    [InlineData("Thing", "conv.AsThing()", "elsewhere")]
    [InlineData("Spot", "conv.ToSpot()", "elsewhere")]
    [InlineData("Task<int>", "Task.FromResult(1)", "elsewhere")]
    [InlineData("Task<int>", "Task.FromResult<int>(1)", "elsewhere")]
    [InlineData("ValueTask<int>", "ValueTask.FromResult(1)", "elsewhere")]
    [InlineData("Tuple<int, string>", "Tuple.Create(1, \"a\")", "apparent")]
    [InlineData("KeyValuePair<int, string>", "KeyValuePair.Create(1, \"a\")", "apparent")]
    [InlineData("Gen<int>", "Gen.Of(1)", "apparent")]
    [InlineData("Gen<int>", "Gen.Of<int>(1)", "apparent")]
    [InlineData("Gen<int>", "Gen.Fixed()", "apparent")]
    [InlineData("Gen<string>", "Gen<int>.Other()", "elsewhere")]
    [InlineData("Afar.Gen<int>", "Gen.Far()", "elsewhere")]
    [InlineData("Gen<int>", "new Gen().Next()", "elsewhere")]
    [InlineData("List<int>", "conv.ToList()", "apparent")]
    [InlineData("List<int>", "conv?.ToList(1)", "apparent")]
    [InlineData("List<int>", "Enumerable.ToList(numbers)", "apparent")]
    [InlineData("List<int>", "numbers.ToList()", "elsewhere")]
    [InlineData("List<int>", "numbers?.ToList()", "elsewhere")]
    [InlineData("List<int>", "numbers.Skip(1).ToList()", "apparent")]
    [InlineData("Gen<Thing>", "given.ToGen()", "apparent")]
    [InlineData("Gen<T>", "new T().ToGen()", "elsewhere")]
    [InlineData("Thing", "((Spot*)null)->ToThing()", "elsewhere")]
    [InlineData("Thing[]", "conv.To()", "apparent")]
    [InlineData("Thing", "checked((Thing)Get.Any())", "apparent")]
    [InlineData("Gen<int>", "unchecked((Gen.Of(1)))", "apparent")]
    [InlineData("Thing", "(checked((Thing)Get.Any()))", "elsewhere")]
    [InlineData("Thing", "checked(given)", "elsewhere")]
    [InlineData("(Thing, bool)", "(new Thing(), given is IThing)", "apparent")]
    [InlineData("(Thing, bool)", "(new Thing(), given is null)", "elsewhere")]
    [InlineData("Thing[]", "new[] { new Thing() }", "elsewhere")]
    [InlineData("Thing", "await Thing.CreateAsync()", "elsewhere")]
    [InlineData("Thing", "flag ? given : new()", "elsewhere")]
    [InlineData("DayOfWeek", "DayOfWeek.Monday", "elsewhere")]
    [InlineData("(int x, Thing y)", "Get.Named()", "elsewhere")]
    public void OnePreferenceDecidesInBothDirections(string type, string value, string decidedBy)
    {
        var written = type + " a = " + value + ";";
        var inferred = "var a = " + value + ";";

        Assert.Equal(decidedBy + ": " + type + " in " + written, Told(Only(decidedBy, "var", "type"), written));
        Assert.Equal("", Told(Only(decidedBy, "type", "var"), written));

        Assert.Equal(decidedBy + ": var in " + inferred, Told(Only(decidedBy, "type", "var"), inferred));
        Assert.Equal("", Told(Only(decidedBy, "var", "type"), inferred));

        Assert.Equal("", Told(Only(decidedBy, "off", "var"), written));
        Assert.Equal("", Told(Only(decidedBy, "off", "type"), inferred));
    }

    /// <summary>
    /// A literal names its type only while built-in types are asked to be "var", whether or not that check reports.
    /// </summary>
    /// <param name="type">The type of the variable.</param>
    /// <param name="value">Its value.</param>
    [Theory]
    [InlineData("(Thing, int)", "(new Thing(), 1)")]
    [InlineData("ReadOnlySpan<byte>", "\"a\"u8")]
    public void ALiteralGoesByThePreferenceForBuiltInTypes(string type, string value)
    {
        var written = type + " a = " + value + ";";
        var silent = new VariableOptions { Apparent = Option("var"), Elsewhere = Option("type"), PreferBuiltInVar = true };

        Assert.Equal("apparent: " + type + " in " + written, Told("var var type", written));
        Assert.Equal("elsewhere: " + type + " in " + written, Told("type type var", written));
        Assert.Equal("elsewhere: var in var a = " + value + ";", Told("type var type", "var a = " + value + ";"));
        Assert.Equal("apparent: " + type + " in " + written, Found(silent, written));
        Assert.Equal("", Told("off var type", written));
    }

    /// <summary>
    /// The type alone is marked, without "ref" and the like. A change counts from the declaration to its value, and never in
    /// the body or in the rest of a loop's header.
    /// </summary>
    /// <param name="code">The statements.</param>
    /// <param name="expected">The type marked and the code a change has to touch.</param>
    [Theory]
    [InlineData("for(int i = 0; i < 1; i++) { }", "built-in: int in int i = 0")]
    [InlineData("using(MemoryStream a = new MemoryStream()) { flag = true; }", "apparent: MemoryStream in using(MemoryStream a = new MemoryStream())")]
    [InlineData("using MemoryStream a = new MemoryStream();", "apparent: MemoryStream in using MemoryStream a = new MemoryStream();")]
    [InlineData("ref int a = ref numbers[0];", "built-in: int in ref int a = ref numbers[0];")]
    [InlineData("ref readonly int a = ref numbers[0];", "built-in: int in ref readonly int a = ref numbers[0];")]
    [InlineData("ref Thing a = ref Thing.Place();", "apparent: Thing in ref Thing a = ref Thing.Place();")]
    [InlineData("Box<\nint> a =\nnew Box<int>();", "apparent: Box<\nint> in Box<\nint> a =\nnew Box<int>();")]
    [InlineData("global::Thing a = given; int b = 1;", "built-in: int in int b = 1;; elsewhere: global::Thing in global::Thing a = given;")]
    public void TheTypeIsMarkedAndTheDeclarationCounts(string code, string expected)
    {
        Assert.Equal(expected, Told("var var var", code));
    }

    /// <summary>
    /// "var" would not compile or would declare another type. The file shows that, so nothing is said.
    /// </summary>
    /// <param name="code">The declaration.</param>
    [Theory]
    [InlineData("int a = default;")]
    [InlineData("Thing a = new();")]
    [InlineData("Sibling a = null;")]
    [InlineData("int[] a = { 1 };")]
    [InlineData("int[] a = [1];")]
    [InlineData("int? a = flag ? 1 : null;")]
    [InlineData("long a = 1;")]
    [InlineData("int? a = 1;")]
    [InlineData("IThing a = new Thing();")]
    [InlineData("Thing a = 1;")]
    [InlineData("Span<int> a = stackalloc int[2];")]
    [InlineData("void* a = stackalloc byte[256];")]
    [InlineData("void* a = stackalloc[] { 1 };")]
    [InlineData("void* a = stackalloc Sibling[2];")]
    [InlineData("Func<int> a = () => 1;")]
    [InlineData("Func<int> a = Get.Number;")]
    [InlineData("dynamic a = Get.Dynamic();")]
    [InlineData("int a = Get.Dynamic();")]
    [InlineData("List<object> a = new List<dynamic>();")]
    [InlineData("(int p, Thing q) a = Get.Named();")]
    [InlineData("IThing a = new Sibling();")]
    [InlineData("IEnumerable<Sibling> a = new List<Sibling>();")]
    public void ATypeThatTheValueDoesNotGiveStays(string code)
    {
        Assert.Equal("", Told("var var var", code));
    }

    /// <summary>
    /// With "var" the variable's own name in its value means the variable, even where it was the name of a type. A type
    /// position, a member after a dot and a parameter of a lambda are not affected.
    /// </summary>
    /// <param name="code">The declaration.</param>
    /// <param name="marked">The type marked, or nothing.</param>
    [Theory]
    [InlineData("int a = (a = 1);", "")]
    [InlineData("Thing Thing = Thing.Create();", "")]
    [InlineData("Thing Thing = Thing.Empty;", "")]
    [InlineData("Thing Thing = new Thing();", "apparent: Thing")]
    [InlineData("Thing Thing = (Thing)Get.Any();", "apparent: Thing")]
    [InlineData("Conv Next = conv.Next;", "elsewhere: Conv")]
    [InlineData("int count = numbers.Count(count => count > 0);", "built-in: int")]
    public void ANameInItsOwnValueStopsVar(string code, string marked)
    {
        Assert.Equal(marked.Length == 0 ? "" : marked + " in " + code, Told("var var var", code));
    }

    /// <summary>
    /// A type can only be written when each of its parts has a name that can be used there.
    /// </summary>
    /// <param name="value">The value of the variable.</param>
    /// <param name="canBeWritten">Whether its type can be.</param>
    [Theory]
    [InlineData("new { X = 1 }", false)]
    [InlineData("new[] { new { X = 1 } }", false)]
    [InlineData("Get.ListOf(new { X = sibling.Value })", false)]
    [InlineData("(given, new { X = 1 })", false)]
    [InlineData("delegate(ref int p) { return p; }", false)]
    [InlineData("Holder.Hide()", false)]
    [InlineData("x => x", false)]
    [InlineData("null", false)]
    [InlineData("Own()", true)]
    [InlineData("() => 1", true)]
    [InlineData("Get.Dynamic()", true)]
    [InlineData("new List<(T, Thing[])>()", true)]
    [InlineData("new delegate*<Thing, void>[1]", true)]
    public void OnlyATypeThatCanBeWrittenIsAskedFor(string value, bool canBeWritten)
    {
        var told = Told("type type type", "var a = " + value + ";");

        Assert.Equal(canBeWritten, told.Length > 0);
        Assert.DoesNotContain("?", told);
    }

    /// <summary>
    /// Constants, several variables at once, a variable without a value, "fixed" and "scoped" are for no check.
    /// </summary>
    /// <param name="code">The statements.</param>
    [Theory]
    [InlineData("const int a = 1;")]
    [InlineData("int a = 1, b = 2;")]
    [InlineData("for(int i = 0, j = 0; i < 1; i++) { }")]
    [InlineData("int a; a = 1;")]
    [InlineData("fixed(int* a = numbers) { }")]
    [InlineData("scoped Span<int> a = new Span<int>(numbers);")]
    [InlineData("scoped var a = new Span<int>(numbers);")]
    [InlineData("using(given) { }")]
    [InlineData("for(; flag; ) { }")]
    [InlineData("Thing a = ;")]
    public void OtherDeclarationsAreLeftAlone(string code)
    {
        Assert.Equal("", Told("var var var", code));
        Assert.Equal("", Told("type type type", code));
    }

    /// <summary>
    /// Where a type or an alias is named "var", the word stands for that type and neither form can change into the other.
    /// </summary>
    [Fact]
    public void ATypeNamedVarStopsBothDirections()
    {
        var code = "int a = 1; var b = 1; @var c = null;";
        var member = "class C { void M() { int a = 1; var b = 1; } }";

        Assert.Equal("", FoundIn(Options("var var var"), code, "class var { }"));
        Assert.Equal("", FoundIn(Options("type type type"), code, "class var { }"));

        // one in a namespace is only in the way there
        Assert.Equal("", FoundIn(Options("type type type"), "", "namespace N { class var { } " + member + " }"));
        Assert.Equal("built-in: var in var b = 1;", FoundIn(Options("type type type"), "", "namespace N { class var { } } " + member));

        Assert.Equal("", FoundIn(Options("var var var"), "", "class C<var> { void M() { int a = 1; } }"));
        Assert.Equal("", FoundIn(Options("var var var"), "", "namespace N { using var = System.Int32; class C { void M() { int a = 1; } } }"));
        Assert.Equal("built-in: int in int a = 1;", FoundIn(Options("var var var"), "", "class var<T> { void M() { int a = 1; } }"));
    }

    /// <summary>
    /// What is in another file leaves the kind or the type of a variable open. That is said once, only where a kind that is
    /// still possible would ask for the change.
    /// </summary>
    /// <param name="preferences">The preferences.</param>
    /// <param name="code">The declaration.</param>
    /// <param name="isNoted">Whether something is said.</param>
    [Theory]
    [InlineData("type var type", "Thing a = Sibling.Create();", true)]
    [InlineData("type type var", "Thing a = Sibling.Create();", true)]
    [InlineData("var type type", "Thing a = Sibling.Create();", false)]
    [InlineData("type var type", "Thing a = Thing.InOtherPart();", true)]
    [InlineData("type var type", "Thing a = sibling.Find();", false)]
    [InlineData("type type var", "Thing a = sibling.Find();", true)]
    [InlineData("type var type", "Thing a = sibling.ToThing();", true)]
    [InlineData("type var type", "Thing a = InOtherPart();", false)]
    [InlineData("type var type", "Thing a = checked(Sibling.Create());", true)]
    [InlineData("type var type", "List<Thing> a = sibling.ToList();", true)]
    [InlineData("type var type", "List<Thing> a = numbers.ToList(sibling);", false)]
    [InlineData("type type var", "List<Thing> a = numbers.ToList(sibling);", true)]
    [InlineData("type var type", "Gen<int> a = Gen.InOtherPart();", true)]
    [InlineData("type var type", "Task<int> a = Task.InOtherPart();", false)]
    [InlineData("var type var", "var a = Half.Of();", true)]
    [InlineData("var var type", "var a = Half.Of();", true)]
    [InlineData("var type type", "int a = Sibling.Create();", true)]
    [InlineData("type var var", "int a = Sibling.Create();", false)]
    [InlineData("type var type", "Sibling a = new Sibling();", true)]
    [InlineData("var type var", "Sibling a = new Sibling();", false)]
    [InlineData("type type var", "List<Thing> a = Get.ListOf(sibling.Value);", true)]
    [InlineData("type var var", "var a = InOtherPart();", true)]
    [InlineData("var type var", "var a = InOtherPart();", false)]
    [InlineData("var type var", "var a = Sibling.Create();", true)]
    [InlineData("var var type", "var a = Get.ListOf(sibling.Value);", true)]
    [InlineData("var type var", "var a = new List<Sibling>();", true)]
    [InlineData("type var type", "var a = new List<Sibling>();", false)]
    [InlineData("var type var", "var a = new delegate*<Sibling, void>[1];", true)]
    [InlineData("var var var", "var a = Sibling.Create();", false)]
    public void WhatIsNotKnownIsSaidWhereItMatters(string preferences, string code, bool isNoted)
    {
        Assert.Equal(isNoted ? "?" : "", Told(preferences, code));
    }

    /// <summary>
    /// With an argument that is not known the compiler gives a call the type of the methods it sees. The file that declares
    /// Sibling also has Thing.Parse(int), which returns an int and is the one meant: without that file nothing is asked, and
    /// something is said only where a kind the variable can then be of would ask for the change. A call made on the result
    /// is as open: Load and Rows give arrays here and lists there. One made on a known array is not.
    /// </summary>
    /// <param name="preferences">The preferences.</param>
    /// <param name="code">The statements.</param>
    /// <param name="alone">What is told without the other file.</param>
    /// <param name="complete">What is told with it.</param>
    [Theory]
    [InlineData("type var type", "Thing a = Thing.Parse(sibling.Value);", "?", "")]
    [InlineData("var type var", "Thing a = Thing.Parse(sibling.Value);", "", "")]
    [InlineData("var type type", "int a = Thing.Parse(sibling.Value);", "?", "built-in: int in int a = Thing.Parse(sibling.Value);")]
    [InlineData("type type var", "IThing a = Thing.Parse(sibling.Value);", "?", "")]
    [InlineData("type var var", "var a = Thing.Parse(sibling.Value);", "?", "built-in: var in var a = Thing.Parse(sibling.Value);")]
    [InlineData("var type var", "var a = Thing.Parse(sibling.Value);", "?", "")]
    [InlineData("var type var", "var a = given[sibling.Value];", "", "")]
    [InlineData("var var var", "var a = Thing.Parse(sibling.Value);", "", "")]
    [InlineData("type var var", "var a = Get.ListOf(Thing.Parse(sibling.Value));", "?", "")]
    [InlineData("off var var", "var x = Thing.Parse(sibling.Value); Thing a = x;", "?", "")]
    [InlineData("off var var", "foreach(var x in Get.ListOf(Thing.Parse(sibling.Value))) { Thing a = x; }", "?", "")]
    [InlineData("off type off", "var source = Load(sibling.Value); var a = source.ToList();", "?", "apparent: var in var a = source.ToList();")]
    [InlineData("off var off", "var source = Load(sibling.Value); List<int> a = source.ToList();", "?", "apparent: List<int> in List<int> a = source.ToList();")]
    [InlineData("off type off", "var a = Rows(sibling.Value)?[0]?.ToList();", "?", "apparent: var in var a = Rows(sibling.Value)?[0]?.ToList();")]
    [InlineData("off var off", "List<int> a = Rows(sibling.Value)?[0]?.ToList();", "?", "apparent: List<int> in List<int> a = Rows(sibling.Value)?[0]?.ToList();")]
    [InlineData("off type off", "var a = Load(sibling.Value).Append(1);", "", "")]
    [InlineData("off off var", "List<Thing> a = numbers.Select(n => Thing.Parse(sibling.Value)).ToList();", "", "")]
    [InlineData("off var off", "IEnumerable<int> a = Load(sibling.Value).ToList();", "", "")]
    [InlineData("off var off", "int[] a = Load(sibling.Value).ToArray();", "", "")]
    [InlineData("off type off", "var source = numbers; var a = source.ToList();", "", "")]
    [InlineData("off var off", "var source = numbers; List<int> a = source.ToList();", "", "")]
    [InlineData("off off var", "var source = numbers; List<int> a = source.ToList();", "elsewhere: List<int> in List<int> a = source.ToList();", "elsewhere: List<int> in List<int> a = source.ToList();")]
    public void AnUnknownArgumentLeavesTheTypeOpen(string preferences, string code, string alone, string complete)
    {
        Assert.Equal(alone, Told(preferences, code));
        Assert.Equal(complete, FoundWith(Options(preferences), code, SiblingFile));
    }

    /// <summary>
    /// An argument that is not known does not matter where the value names its type, where a delegate gives it, or where the
    /// methods are chosen all the same. An argument that gets its type from the method is known.
    /// </summary>
    /// <param name="code">The declaration.</param>
    /// <param name="expected">What is told, with the file that declares Sibling and without it.</param>
    [Theory]
    [InlineData("Thing a = (Thing)Thing.Parse(sibling.Value);", "apparent: Thing")]
    [InlineData("Uri a = new Uri(sibling.Text);", "apparent: Uri")]
    [InlineData("Thing a = ((Func<int, Thing>)null)(sibling.Value);", "elsewhere: Thing")]
    [InlineData("Thing a = Thing.Parse(null);", "apparent: Thing")]
    [InlineData("List<Thing> a = Get.ListOf<Thing>(new());", "elsewhere: List<Thing>")]
    [InlineData("string a = nameof(sibling.Value);", "built-in: string")]
    [InlineData("int a = numbers[sibling.Value];", "built-in: int")]
    [InlineData("int a = numbers.Count(count => count == sibling.Value);", "built-in: int")]
    [InlineData("bool a = flag && Thing.Parse(sibling.Value) != null;", "built-in: bool")]
    [InlineData("Task a = Task.Run(() => { Thing.Parse(sibling.Value); });", "apparent: Task")]
    public void ATypeThatDoesNotRestOnTheArgumentIsKnown(string code, string expected)
    {
        Assert.Equal(expected + " in " + code, Told("var var var", code));
        Assert.Equal(expected + " in " + code, FoundWith(Options("var var var"), code, SiblingFile));
    }

    /// <summary>
    /// With the checks off nothing is looked at, whatever the file is missing.
    /// </summary>
    [Fact]
    public void ChecksThatAreOffSayNothing()
    {
        Assert.Equal("", Told("off off off", "int a = 1; var b = 1; var c = Sibling.Create();"));
        Assert.Equal("", Found(new VariableOptions { PreferBuiltInVar = true }, "int a = 1; Thing b = Sibling.Create();"));
    }

    private static string Only(string category, string choice, string others)
    {
        var words = new string[] { others, others, others };

        words[Array.IndexOf(new string[] { "built-in", "apparent", "elsewhere" }, category)] = choice;

        return string.Join(" ", words);
    }

    private static string Told(string preferences, string code)
    {
        return Found(Options(preferences), code);
    }

    // for built-in types, for apparent types and for the rest: "var", "type" or "off"
    private static VariableOptions Options(string preferences)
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

    // options of one choice differ in nothing but being different objects
    private static StyleOption Option(ReadOnlySpan<char> word)
    {
        if(word.SequenceEqual("off"))
            return null;

        var isVar = word.SequenceEqual("var");

        return new StyleOption { Id = isVar ? "IDE0007" : "IDE0008", Choice = isVar ? StylePreference.ImplicitType : StylePreference.ExplicitType };
    }

    private static string Found(VariableOptions options, string code)
    {
        return FoundIn(options, code, "");
    }

    private static string FoundIn(VariableOptions options, string code, string declarations)
    {
        return FoundAmong(options, new SyntaxTree[] { Parsed(Members + code + "\n} }\n" + declarations) });
    }

    private static string FoundWith(VariableOptions options, string code, string otherFile)
    {
        return FoundAmong(options, new SyntaxTree[] { Parsed(Members + code + "\n} }\n"), Parsed(otherFile) });
    }

    private static SyntaxTree Parsed(string source)
    {
        return CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);
    }

    // looks at the first file, with the others in the same compilation
    private static string FoundAmong(VariableOptions options, SyntaxTree[] trees)
    {
        var tree = trees[0];
        var settings = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);
        var model = CSharpCompilation.Create("Sample", trees, _references, settings).GetSemanticModel(tree);
        var result = VariableTypeChecks.Find(model, options);
        var places = new List<string>();

        AddPlaces(places, "built-in", tree, result.MatchesOf(options.BuiltIn));
        AddPlaces(places, "apparent", tree, result.MatchesOf(options.Apparent));
        AddPlaces(places, "elsewhere", tree, result.MatchesOf(options.Elsewhere));

        return string.Join("; ", places) + (result.MissingBinding ? "?" : "");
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