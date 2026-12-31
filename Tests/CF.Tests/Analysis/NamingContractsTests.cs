using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Names that an interface or a base class decides. One rule asks for a capital everywhere. An answer holds the names that
/// break it, and ends in "?" when one was left out because the file does not tell enough.
/// </summary>
public sealed class NamingContractsTests
{
    private static readonly IReadOnlyList<MetadataReference> _references = LoadReferences();

    /// <summary>
    /// The interface most samples implement; its own names are told first.
    /// </summary>
    private static string Contract { get; } = """
        interface IContract { void run(); int size { get; } event System.Action done; static abstract void make(); }

        """;

    private static string OfContract { get; } = "run size done make";

    /// <summary>
    /// A member that implements an interface is not told, and one that only has the same name is.
    /// </summary>
    /// <param name="code">The code after the interface.</param>
    /// <param name="expected">The names told of it.</param>
    [Theory]
    [InlineData("class C : IContract { public void run() { } public int size { get; } public event System.Action done; public static void make() { } }", "")]
    [InlineData("struct S : IContract { public void run() { } public int size { get; } public event System.Action done; public static void make() { } }", "")]
    [InlineData("abstract class C : IContract { public void run() { } public void run(int A) { } public static void make(int A) { } }", " run make")]
    [InlineData("record R(int size, int other) : IContract { public void run() { } public event System.Action done; public static void make() { } }", " other")]
    [InlineData("partial class C : IOne { public partial void one(); } partial class C { public partial void one() { } } interface IOne { void one(); }", " one")]
    [InlineData("class C<T> : IOne<T> { public void one(T A) { } } interface IOne<T> { void one(T A); }", " one")]
    [InlineData("class C : IOne { public void one(Missing A) { } } interface IOne { void one(Missing A); }", " one")]
    [InlineData("class C { public void run() { } } class D : C, IOne { } interface IOne { void run(); }", " run run")]
    public void KnownInterfaceDecidesTheName(string code, string expected)
    {
        Assert.Equal(OfContract + expected, Told(Contract + code));
    }

    /// <summary>
    /// Members whose name is decided elsewhere still have parameters of their own, and so does the declaration that decides.
    /// </summary>
    [Fact]
    public void ParametersOfExemptMembersAreTold()
    {
        var code = """
            interface IOne { void implicitOne(int A); void explicitOne(int A); }
            abstract class Base { public abstract void overridden(int A); }
            class C : Base, IOne
            {
                public override void overridden(int a) { }
                public void implicitOne(int b) { }
                void IOne.explicitOne(int c) { }
                public static extern void native(int d);
                public new void ToString() { }
                public void hidden() { }
            }
            class D : C { public new void hidden() { } }
            """;

        Assert.Equal("implicitOne explicitOne overridden a b c d hidden hidden", Told(code));
    }

    /// <summary>
    /// An interface that is not in the file could ask for any public member, whichever part of the type lists it and whatever
    /// else resolves.
    /// </summary>
    /// <param name="code">The file.</param>
    [Theory]
    [InlineData("class C : IMissing { public void a() { } }")]
    [InlineData("class C : IMissing { public int a { get; } }")]
    [InlineData("class C : IMissing { public event System.Action a, b; }")]
    [InlineData("class C : IMissing { public static void a() { } }")]
    [InlineData("class C : Missing { public void a() { } }")]
    [InlineData("class C : System.IO.MemoryStream, IMissing { public void a() { } }")]
    [InlineData("struct S : IMissing { public void a() { } }")]
    [InlineData("struct S : System.IDisposable, IMissing { public void Dispose() { } public void a() { } }")]
    [InlineData("record R(int a) : IMissing;")]
    [InlineData("partial class C { public void a() { } } partial class C : IMissing { }")]
    [InlineData("interface IKnown : IMissing { } class C : IKnown { public void a() { } }")]
    [InlineData("interface IKnown : IMissing { } class Base : IKnown { } class C : Base, IKnown { public void a() { } }")]
    [InlineData("interface IKnown : IMissing { } interface INext : IKnown { } class Base : IKnown { } class C : Base, INext { public void a() { } }")]
    [InlineData("using System; class C : IEquatable { public void a() { } }")]
    [InlineData("record R(int a) : Missing(a);")]
    public void UnresolvedInterfaceLeavesTheNameOut(string code)
    {
        Assert.Equal("?", Told(code));
    }

    /// <summary>
    /// What cannot be there for the unresolved type is told as usual, without a note.
    /// </summary>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names told.</param>
    [Theory]
    [InlineData("class C : IMissing { void a() { } internal int b { get; } protected event System.Action c; }", "a b c")]
    [InlineData("class C : IMissing { public int a; public void M(int b) { int c = b; } public class d { public void e() { } } }", "a b c d e")]
    [InlineData("interface I : IMissing { void a(); }", "a")]
    [InlineData("class C(int A) : Missing(A) { public void a() { } }", "a")]
    [InlineData("class Base : IMissing { } class C : Base { public void a() { } }", "a")]
    [InlineData("class C : System.IEquatable<Missing> { public void a() { } }", "a")]
    [InlineData("class C : System.IDisposable { public void Dispose() { } public Missing a() { return null; } }", "a")]
    [InlineData("interface IKnown : IMissing { } class Base : IKnown { public void Run() { } } class C : Base { public void a() { } }", "a")]
    [InlineData("interface IOne { void one(Missing A); } class Base : IOne { } class C : Base { public void one(Missing A) { } }", "one one")]
    [InlineData("interface IOne { void one(string A); } class Base : IOne { public void one(string A) { } } class C : Base { public new void one(Missing A) { } }", "one one")]
    [InlineData("interface IOne { void one(string A); } class Base : IOne { public void one(string A) { } } class C : Base, IOne { public void one(int A) { } }", "one one")]
    [InlineData("interface IOne { void one(string A); } class Base : IOne { public void one(string A) { } } class C : Base, IOne { public void one(Missing A, int B) { } }", "one one")]
    [InlineData("interface IOne { void one(string A); } class Base : IOne { public void one(string A) { } } class C : Base, IOne { public new void one(string A) { } public void one(Missing A) { } }", "one one")]
    public void CertainNamesAreTold(string code, string expected)
    {
        Assert.Equal(expected, Told(code));
    }

    /// <summary>
    /// The note is about names that were left out: a member that suits its rule gives none, and neither does one whose rule is
    /// turned off.
    /// </summary>
    [Fact]
    public void NameThatBreaksNoRuleGivesNoNote()
    {
        Assert.Equal("", Told("class C : IMissing { public void Good() { } public int Size { get; } }"));

        var off = new NamingRule
        {
            Name = "off",
            Group = NamingGroup.Parse(null, null, null),
            Convention = NamingConvention.Parse(null, null, null, "pascal_case")
        };

        Assert.False(Find("class C : IMissing { public void bad() { } }", off).MissingBinding);
    }

    /// <summary>
    /// Only the names in doubt are left out of a file, the others stay.
    /// </summary>
    [Fact]
    public void OtherNamesOfTheFileStay()
    {
        var code = """
            class first { public void second() { } }
            struct Doubtful : IMissing { public void maybe(int third) { } int fourth; }
            class C { public void fifth() { } }
            """;

        Assert.Equal("first second third fourth fifth?", Told(code));
    }

    /// <summary>
    /// A signature with a type that does not resolve can be the one an interface asks for by that name.
    /// </summary>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names told, first that of the interface.</param>
    [Theory]
    [InlineData("interface IOne { void one(Other.Missing A); } class C : IOne { public void one(Missing A) { } }", "one?")]
    [InlineData("interface IOne { void one<T>(Other.Missing A); } class C : IOne { public void one<T>(Missing A) { } }", "one?")]
    [InlineData("interface IOne { static abstract void one(Other.Missing A); } class C : IOne { public static void one(Missing A) { } }", "one?")]
    [InlineData("interface IOne { Other.Missing one { get; } } class C : IOne { public Missing one { get; } }", "one?")]
    [InlineData("interface IOne { event Other.Missing one; } class C : IOne { public event Missing one; }", "one?")]
    [InlineData("interface IOne { void one(Other.Missing A); } interface INext : IOne { } class C : INext { public void one(Missing A) { } }", "one?")]
    [InlineData("interface IOne { void one(Other.Missing A); } class C : IOne { public void one(Missing A) { } public void one() { } }", "one one?")]
    public void UnresolvedSignatureCanBeTheOneAskedFor(string code, string expected)
    {
        Assert.Equal(expected, Told(code));
    }

    /// <summary>
    /// A type that lists an interface again takes over what its base class, or the interface itself, does for it. The model
    /// names that other implementation until every type of the signature resolves.
    /// </summary>
    /// <param name="alias">What the type Payload is, which another file of the project can say.</param>
    /// <param name="code">The file, without the alias.</param>
    [Theory]
    [InlineData("System.String", "interface IOne { void one(string A); } class Base : IOne { public void one(string A) { } } class C : Base, IOne { public new void one(Payload A) { } }")]
    [InlineData("System.String", "interface IOne { void one(Payload A); } class Base : IOne { public void one(Payload A) { } } class C : Base, IOne { public new void one(string A) { } }")]
    [InlineData("System.String", "interface IOne { string one { get; } } class Base : IOne { public string one { get; } } class C : Base, IOne { public new Payload one { get; } }")]
    [InlineData("System.Action", "interface IOne { event System.Action one; } class Base : IOne { public event System.Action one; } class C : Base, IOne { public new event Payload one; }")]
    [InlineData("System.String", "interface IOne { void one(string A); } interface INext : IOne { } class Base : IOne { public void one(string A) { } } class C : Base, INext { public new void one(Payload A) { } }")]
    [InlineData("System.String", "interface IOne { void one(string A); } class Base : IOne { void IOne.one(string A) { } } class C : Base, IOne { public void one(Payload A) { } }")]
    [InlineData("System.String", "interface IOne { void one(string A) { } } class C : IOne { public void one(Payload A) { } }")]
    public void RelistedInterfaceCanTakeTheUnresolvedMember(string alias, string code)
    {
        Assert.Equal("one?", Told(code));
        Assert.Equal("one", Told("global using Payload = " + alias + "; " + code));
    }

    /// <summary>
    /// An overload beside the implementation of a base class is told as soon as its types are known.
    /// </summary>
    [Fact]
    public void DistinctOverloadOfRelistedInterfaceIsTold()
    {
        var code = """
            interface IOne { void one(string A); }
            class Base : IOne { public void one(string A) { } }
            class C : Base, IOne { public void one(Payload A) { } }
            """;

        Assert.Equal("one?", Told(code));
        Assert.Equal("one one", Told("global using Payload = System.Int32; " + code));
    }

    /// <summary>
    /// A member that differs from the one asked for in more than its types cannot implement it, whatever those types are.
    /// </summary>
    /// <param name="code">The file.</param>
    [Theory]
    [InlineData("interface IOne { void one(Missing A); } partial class C : IOne { public void one() { } }")]
    [InlineData("interface IOne { void one(); } partial class C : IOne { public void one(Missing A) { } }")]
    [InlineData("interface IOne { void one(Missing A); } partial class C : IOne { public void one<T>(Missing A) { } }")]
    [InlineData("interface IOne { void one(Missing A); } partial class C : IOne { public static void one(Missing A) { } }")]
    [InlineData("interface IOne { static abstract void one(Missing A); } partial class C : IOne { public void one(Missing A) { } }")]
    [InlineData("interface IOne { Missing one { get; } } partial class C : IOne { public static Missing one { get; } }")]
    [InlineData("interface IOne { event Missing one; } partial class C : IOne { public static event Missing one; }")]
    public void UnresolvedTypesDoNotExcuseAnotherShape(string code)
    {
        Assert.Equal("one one", Told(code));
    }

    private static string Told(string code)
    {
        var rule = new NamingRule
        {
            Name = "capital",
            Group = NamingGroup.Parse(null, null, null),
            Convention = NamingConvention.Parse(null, null, null, "pascal_case"),
            Option = new StyleOption()
        };
        var result = Find(code, rule);
        var names = new List<string>();

        foreach(var match in result.Matches)
        {
            names.Add(match.Name);
        }

        return string.Join(" ", names) + (result.MissingBinding ? "?" : "");
    }

    private static NamingResult Find(string code, NamingRule rule)
    {
        var tree = CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken);
        var trees = new SyntaxTree[] { tree };
        var compilation = CSharpCompilation.Create("Sample", trees, _references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return NamingChecks.Find(compilation.GetSemanticModel(tree), new NamingRule[] { rule });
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