using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Rules;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Which check speaks for which declaration, as the SDK reports them. When a body can change is for
/// <see cref="BodyConversionTests" />. Every node of a file is checked once, and what is found is told as the ID and the
/// code marked.
/// </summary>
public sealed class DeclarationBodiesTests
{
    private static string OneOfEach { get; } = "class C { int M() { return F(); int F() => 1; } C() => M();"
        + " public static implicit operator int(C c) => 2; public static C operator -(C c) => c; }";

    /// <summary>
    /// Each declaration is reported once and by its own check, in both directions.
    /// </summary>
    /// <param name="id">The check.</param>
    /// <param name="member">The declaration, with "$" for its body.</param>
    /// <param name="expression">What is behind the arrow.</param>
    /// <param name="statement">The same in braces.</param>
    [Theory]
    [InlineData("IDE0022", "async Task<int> M() $", "await F()", "return await F();")]
    [InlineData("IDE0022", "void I.M() $", "F()", "F();")]
    [InlineData("IDE0021", "C(int i) : base(i) $", "_i = i", "_i = i;")]
    [InlineData("IDE0021", "static C() $", "F()", "F();")]
    [InlineData("IDE0023", "public static implicit operator int(C c) $", "c._i", "return c._i;")]
    [InlineData("IDE0023", "public static explicit operator C(int i) $", "new C(i)", "return new C(i);")]
    [InlineData("IDE0024", "public static C operator +(C a, C b) $", "a", "return a;")]
    [InlineData("IDE0024", "public void operator +=(int i) $", "_i += i", "_i += i;")]
    [InlineData("IDE0061", "void M() { F(); int F() $ }", "1", "return 1;")]
    public void EachDeclarationHasItsOwnCheck(string id, string member, string expression, string statement)
    {
        var arrow = "class C { " + member.Replace("$", "=> " + expression + ";", StringComparison.Ordinal) + " }";
        var braces = "class C { " + member.Replace("$", "{ " + statement + " }", StringComparison.Ordinal) + " }";

        Assert.Equal(id + " => " + expression, Told(arrow, AllOn(StylePreference.BlockBody), null));
        Assert.Equal(id + " " + statement, Told(braces, AllOn(StylePreference.ExpressionBody), "7.0"));
    }

    /// <summary>
    /// A check that is off reports nothing and does not hide another, not even the one that shares its preference.
    /// </summary>
    [Fact]
    public void EachCheckIsOnByItself()
    {
        var option = new StyleOption { Id = "on", Choice = StylePreference.BlockBody, HasVisibleSuffix = true };

        Assert.Equal("", Told(OneOfEach, BodyOptions.AllOff, null));
        Assert.Equal("", Told(OneOfEach, new BodyOptions { Methods = option }, null));
        Assert.Equal("on => 1", Told(OneOfEach, new BodyOptions { LocalFunctions = option }, null));
        Assert.Equal("on => M()", Told(OneOfEach, new BodyOptions { Constructors = option }, null));
        Assert.Equal("on => 2", Told(OneOfEach, new BodyOptions { Conversions = option }, null));
        Assert.Equal("on => c", Told(OneOfEach, new BodyOptions { Operators = option }, null));
    }

    /// <summary>
    /// Finalizers, bodies that belong to other checks and declarations with no body are left alone in both forms.
    /// </summary>
    /// <param name="members">The declarations.</param>
    [Theory]
    [InlineData("~C() => F();")]
    [InlineData("~C() { F(); }")]
    [InlineData("int P => 1; int Q { get => 1; set { F(); } } int this[int i] { get { return i; } }")]
    [InlineData("G f = () => 1; G g = () => { return 1; }; G h = delegate { return 1; };")]
    [InlineData("abstract int M(); extern C(); partial void N();")]
    public void OtherDeclarationsStay(string members)
    {
        var text = "class C { " + members + " }";

        Assert.Equal("", Told(text, AllOn(StylePreference.BlockBody), "15.0"));
        Assert.Equal("", Told(text, AllOn(StylePreference.ExpressionBody), "15.0"));
    }

    /// <summary>
    /// A lambda or a local function in a body says nothing of the body around it.
    /// </summary>
    [Fact]
    public void ABodyIsJudgedWithoutWhatIsDeclaredInIt()
    {
        Assert.Equal("", Told("class C { void M() { Run(() => 1); } }", AllOn(StylePreference.BlockBody), null));
        Assert.Equal(
            "IDE0022 return Run(() => { return 1; });",
            Told("class C { int M() { return Run(() => { return 1; }); } }", AllOn(StylePreference.ExpressionBody), "7.0"));
        Assert.Equal(
            "IDE0022 => Run(() => { int F() => 1; return F(); }), IDE0061 => 1",
            Told("class C { int M() => Run(() => { int F() => 1; return F(); }); }", AllOn(StylePreference.BlockBody), null));
    }

    /// <summary>
    /// The C# of the file's own project decides which of the declarations are asked for an arrow.
    /// </summary>
    [Fact]
    public void TheProjectsLanguageCounts()
    {
        var text = "class C { int M() { F(); return 1; void F() { G(); } } C() { M(); } void G() { M(); }"
            + " public static implicit operator int(C c) { return 2; } public static C operator -(C c) { return c; } }";
        var options = AllOn(StylePreference.ExpressionBody);

        Assert.Equal("", Told(text, options, null));
        Assert.Equal("IDE0022 M();, IDE0023 return 2;, IDE0024 return c;", Told(text, options, "6.0"));
        Assert.Equal("IDE0061 G();, IDE0021 M();, IDE0022 M();, IDE0023 return 2;, IDE0024 return c;", Told(text, options, "7.0"));
    }

    private static BodyOptions AllOn(StylePreference form)
    {
        return new BodyOptions
        {
            Methods = Option("IDE0022", form),
            Constructors = Option("IDE0021", form),
            Conversions = Option("IDE0023", form),
            Operators = Option("IDE0024", form),
            LocalFunctions = Option("IDE0061", form),
            Properties = Option("IDE0025", form),
            Indexers = Option("IDE0026", form),
            Accessors = Option("IDE0027", form),
            Lambdas = Option("IDE0053", form),
        };
    }

    private static StyleOption Option(string id, StylePreference form)
    {
        return new StyleOption { Id = id, Choice = form, HasVisibleSuffix = true };
    }

    /// <summary>
    /// What is found in a file, in the order of its nodes. No model is given: these checks need none.
    /// </summary>
    private static string Told(string text, BodyOptions options, string version)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var project = version == null ? null : new ProjectContext(null, null, null, null) { LanguageVersion = Version.Parse(version) };
        var context = new BodyContext(options, project, null);
        var told = new List<string>();

        foreach(var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodesAndSelf())
        {
            var result = new BodyResult();

            DeclarationBodies.Check(node, context, result);

            foreach(var option in result.MatchedOptions)
            {
                foreach(var match in result.MatchesOf(option))
                {
                    told.Add(option.Id + " " + CodeAt(text, match.Location));
                }
            }
        }

        return string.Join(", ", told);
    }

    // every sample is one line
    private static string CodeAt(string text, SourceSpan span)
    {
        return text.AsSpan(span.StartColumn - 1, span.EndColumn - span.StartColumn).ToString();
    }
}