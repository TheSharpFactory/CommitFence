using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Which names of a file are checked, and as what. The answers are those of the SDK's own naming check for the same code. In
/// most samples a name that starts with a capital suits its rule, so the others are the ones that are told.
/// </summary>
public sealed class NamingChecksTests
{
    private static readonly IReadOnlyList<MetadataReference> _references = LoadReferences();

    private static readonly string[] _kinds =
    {
        "namespace", "class", "struct", "interface", "enum", "property", "method", "field", "event", "delegate", "parameter",
        "type_parameter", "local", "local_function"
    };

    private static readonly string[] _accesses =
    {
        "public", "internal", "private", "protected", "protected_internal", "private_protected", "local"
    };

    /// <summary>
    /// Each declaration is of one kind. A record is a class or a struct, and its positional parameters are the properties made of them, if any.
    /// </summary>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names with their kinds, in the order of the file.</param>
    [Theory]
    [InlineData("namespace a.B.c { }", "a namespace, c namespace")]
    [InlineData("namespace a; class b { }", "a namespace, b class")]
    [InlineData("class a<b> { } struct c { } interface d { } enum e { f } delegate void g(int h);",
        "a class, b type_parameter, c struct, d interface, e enum, g delegate, h parameter")]
    [InlineData("record a(int b); record struct c(int d); class e(int f) { int G = f; }",
        "a class, b property, c struct, d property, e class, f parameter")]
    [InlineData("class C { const int a = 1; int b, c; event System.Action d, e; event System.Action f { add { } remove { } } int g { get; } }",
        "a field, b field, c field, d event, e event, f event, g property")]
    [InlineData("class C { C(int a) { } void b<c>(int d) { } int this[int e] { get { return e; } } public static C operator +(C f, C g) { return f; } }",
        "a parameter, b method, c type_parameter, d parameter, e parameter, f parameter, g parameter")]
    [InlineData("static class C { extension<a>(a b) { public void c(int d) { } } }", "a type_parameter, b parameter, c method, d parameter")]
    [InlineData("class C { System.Func<int, int> F = a => a; System.Func<int, int> G = delegate(int b) { return b; }; }", "a parameter, b parameter")]
    [InlineData("class C { void M() { int a = 1, b = 2; const int c = 3; for(var d = 0; d < 1; d++) { } void e<f>(int g) { } } }",
        "a local, b local, c local, d local, e local_function, f type_parameter, g parameter")]
    [InlineData("class C { void M(object O) { foreach(var a in new int[1]) { } foreach(var (b, c) in new (int, int)[1]) { } if(O is string d) { } } }",
        "a local, b local, c local, d local")]
    [InlineData("class C { void M(object O) { switch(O) { case int a: break; } int.TryParse(\"\", out var b); var (c, _) = (1, 2); (int d, var e) = (1, 2); } }",
        "a local, b local, c local, d local, e local")]
    [InlineData("class C { void M() { using(var a = new System.IO.MemoryStream()) { } try { } catch(System.Exception b) { } catch { } } }", "a local, b local")]
    [InlineData("record A(int B); record C(int b) : A(b) { public int b { get; } = b; }", "b property")]
    [InlineData("record A(int b); record C(int b) : A(b);", "b property")]
    public void EachDeclarationHasItsKind(string code, string expected)
    {
        Assert.Equal(expected, Told(code, RulePerKind()));
    }

    /// <summary>
    /// Without a modifier the accessibility is the default of C#, and a parameter has that of its member. The primary
    /// constructor of a type is public or, when the type is abstract, protected. The receiver and the type parameters of an
    /// extension block are public in any class.
    /// </summary>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names with their accessibilities, in the order of the file.</param>
    [Theory]
    [InlineData("class a { class b { } int c; void d(int e) { } } enum f { } file class g { }",
        "a internal, b private, c private, d private, e private, f internal, g internal")]
    [InlineData("public interface a { int b { get; } void c(int d); class e { } private void f() { } }",
        "a public, b public, c public, d public, e public, f private")]
    [InlineData("public class a { protected int b; internal int c; protected internal int d; private protected int e; public int f; }",
        "a public, b protected, c internal, d protected_internal, e private_protected, f public")]
    [InlineData("class a<b>(int c) { int D = c; } abstract class e(int f) { int G = f; } delegate void h(int i);",
        "a internal, b internal, c public, e internal, f protected, h internal, i public")]
    [InlineData("partial class a(int b) { int C = b; } public abstract partial class a { }", "a public, b protected")]
    [InlineData("public static class a { extension(int b) { void c() { } } }", "a public, b public, c private")]
    [InlineData("static class a { extension<b>(b c) { void d(int e) { } } }", "a internal, b public, c public, d private, e private")]
    [InlineData("class C : I { void I.M(int a) { } } interface I { void M(int A); }", "a private")]
    [InlineData("class C { public void M(int a) { int b = a; void c(int d) { } } }", "a public, b local, c local, d local")]
    public void AccessibilityIsTheOneOfTheLanguage(string code, string expected)
    {
        Assert.Equal(expected, Told(code, RulePerAccess()));
    }

    /// <summary>
    /// A modifier counts by its meaning: a constant field is static and a constant local is not, a member of an interface is
    /// abstract as long as it has no code, and "readonly" is for fields alone.
    /// </summary>
    /// <param name="modifier">The modifier a rule requires.</param>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names the rule is for.</param>
    [Theory]
    [InlineData("static", "namespace a { static class b { const int c = 1; static int d; void e() { const int f = 1; static void g() { } } } }", "a, b, c, d, g")]
    [InlineData("const", "class a { const int b = 1; static int c; void d() { const int e = 1; int f = e; } }", "b, e")]
    [InlineData("readonly", "readonly struct a { readonly int b; static readonly int c = 1; readonly int d() { return b; } }", "b, c")]
    [InlineData("async", "class a { async System.Threading.Tasks.Task b() { async void c() { } } System.Threading.Tasks.Task d() { return null; } }", "b, c")]
    [InlineData("abstract", "abstract class a { public abstract int b { get; } int c; } static class d { }", "a, b")]
    [InlineData("abstract", "interface a { int b { get; } event System.Action c; void d(); void e() { } int f { get { return 1; } } static int g; static abstract void h(); }", "a, b, c, d, h")]
    [InlineData("abstract", "partial class a { } abstract partial class a { }", "a")]
    public void ModifiersAreTheOnesThatHold(string modifier, string code, string expected)
    {
        var rule = Rule(modifier, NamingGroup.Parse(null, null, modifier));
        var names = new List<string>();

        foreach(var match in Find(code, rule).Matches)
        {
            names.Add(match.Name);
        }

        Assert.Equal(expected, string.Join(", ", names));
    }

    /// <summary>
    /// Names that no rule is for, and the discard, which suits every rule.
    /// </summary>
    /// <param name="code">The file.</param>
    [Theory]
    [InlineData("using a = System.Int32; enum E { b }")]
    [InlineData("class C { void M() { a: goto a; } (int b, int c) F; object G = new { d = 1 }; }")]
    [InlineData("using System.Linq; class C { object F = from a in new int[1] let b = a select b; }")]
    [InlineData("class C { System.Func<int, int> F = _ => 1; void M() { foreach(var _ in new int[1]) { } } }")]
    [InlineData("static class C { static extern int a(); static extern int b { get; } static void M() { static extern int c(); } }")]
    public void OtherNamesAreNotChecked(string code)
    {
        Assert.Equal("", Told(code, RulePerKind()));
    }

    /// <summary>
    /// The parts of one type, or of one namespace, have one name. The two parts of a method are both told.
    /// </summary>
    /// <param name="code">The file.</param>
    /// <param name="expected">The names with their kinds, in the order of the file.</param>
    [Theory]
    [InlineData("partial class a<b> { int c; } partial class a<b> { int d; }", "a class, b type_parameter, c field, d field")]
    [InlineData("namespace a.b { } namespace a.c { } namespace D.a { }", "a namespace, b namespace, c namespace, a namespace")]
    [InlineData("partial class C { partial void a(int b); } partial class C { partial void a(int b) { } }", "a method, b parameter, a method, b parameter")]
    [InlineData("class C { class a { } } class D { class a { } }", "a class, a class")]
    public void TypeOrNamespaceIsToldOnce(string code, string expected)
    {
        Assert.Equal(expected, Told(code, RulePerKind()));
    }

    /// <summary>
    /// The name is judged and told without its "@" or its escapes, and marked with them.
    /// </summary>
    [Fact]
    public void NameIsMarkedAsItIsWritten()
    {
        var result = Find("class C\n{\n    int @class, \\u0061b;\n}", RulePerKind());

        Assert.Equal(2, result.Matches.Count);

        var first = result.Matches[0];
        var second = result.Matches[1];

        Assert.Equal("class", first.Name);
        Assert.Equal("field", first.Rule.Name);
        Assert.Equal(3, first.Span.StartLine);
        Assert.Equal(9, first.Span.StartColumn);
        Assert.Equal(3, first.Span.EndLine);
        Assert.Equal(15, first.Span.EndColumn);

        Assert.Equal("ab", second.Name);
        Assert.Equal(17, second.Span.StartColumn);
        Assert.Equal(24, second.Span.EndColumn);
    }

    /// <summary>
    /// A rule that is turned off keeps its names from the broader rule, and one for public members finds them although the
    /// code inside them is not looked at.
    /// </summary>
    [Fact]
    public void OnlyTheRuleUsedCounts()
    {
        var code = "public class C { public void a(int b) { int c = b; } void d(int e) { } }";
        var off = new NamingRule
        {
            Name = "off",
            Group = NamingGroup.Parse("method", "public", null),
            Convention = NamingConvention.Parse(null, null, null, "pascal_case")
        };

        Assert.Equal("d methods", Told(code, off, Rule("methods", NamingGroup.Parse("method", "*", null))));
        Assert.Equal("a members, b members", Told(code, Rule("members", NamingGroup.Parse("*", "public", null))));
        Assert.Equal("", Told(code, off));
        Assert.Equal("", Told(code));
    }

    private static NamingRule Rule(string name, NamingGroup group)
    {
        return new NamingRule
        {
            Name = name,
            Group = group,
            Convention = NamingConvention.Parse(null, null, null, "pascal_case"),
            Option = new StyleOption()
        };
    }

    private static NamingRule[] RulePerKind()
    {
        var rules = new NamingRule[_kinds.Length];

        for(var i = 0; i < _kinds.Length; i++)
        {
            rules[i] = Rule(_kinds[i], NamingGroup.Parse(_kinds[i], "*", null));
        }

        return rules;
    }

    private static NamingRule[] RulePerAccess()
    {
        var rules = new NamingRule[_accesses.Length];

        for(var i = 0; i < _accesses.Length; i++)
        {
            rules[i] = Rule(_accesses[i], NamingGroup.Parse("*", _accesses[i], null));
        }

        return rules;
    }

    private static string Told(string code, params NamingRule[] rules)
    {
        var result = Find(code, rules);
        var names = new List<string>();

        foreach(var match in result.Matches)
        {
            names.Add(match.Name + " " + match.Rule.Name);
        }

        Assert.False(result.MissingBinding);

        return string.Join(", ", names);
    }

    private static NamingResult Find(string code, params NamingRule[] rules)
    {
        var tree = CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken);
        var trees = new SyntaxTree[] { tree };
        var compilation = CSharpCompilation.Create("Sample", trees, _references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        return NamingChecks.Find(compilation.GetSemanticModel(tree), rules);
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