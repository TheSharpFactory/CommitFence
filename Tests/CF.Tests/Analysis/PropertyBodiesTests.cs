using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// What is told is what the SDK reports as IDE0025, IDE0026 and IDE0027. Every node of a file is handed in, as a walk does,
/// and a finding is told as its ID and the code the change replaces. The forms are written as in an .editorconfig: "true",
/// "false" and "single" for when_on_single_line, and "" for a check that is off.
/// </summary>
public sealed class PropertyBodiesTests
{
    /// <summary>
    /// A lone getter is told once: as the property's when the property can become an arrow, whatever is asked of accessors,
    /// and as an accessor otherwise.
    /// </summary>
    /// <param name="properties">The form asked of properties.</param>
    /// <param name="accessors">The form asked of accessors.</param>
    /// <param name="member">The property.</param>
    /// <param name="told">The finding.</param>
    [Theory]
    [InlineData("true", "true", "int P { get { return 1; } }", "IDE0025 { get { return 1; } }")]
    [InlineData("true", "false", "int P { get { return 1; } }", "IDE0025 { get { return 1; } }")]
    [InlineData("true", "false", "int P { get => 1; }", "IDE0025 { get => 1; }")]
    [InlineData("single", "", "int P { get => 1; }", "IDE0025 { get => 1; }")]
    [InlineData("false", "true", "int P { get { return 1; } }", "IDE0027 { return 1; }")]
    [InlineData("false", "false", "int P { get => 1; }", "IDE0027 => 1;")]
    [InlineData("false", "false", "int P => 1;", "IDE0025 => 1;")]
    [InlineData("", "true", "int P { get { return 1; } }", "IDE0027 { return 1; }")]
    [InlineData("", "false", "int P => 1;", "")]
    [InlineData("true", "", "int P { get { return F(); } set { G(); } }", "")]
    public void ThePropertyComesBeforeItsGetter(string properties, string accessors, string member, string told)
    {
        var options = new BodyOptions { Properties = Option("IDE0025", properties), Accessors = Option("IDE0027", accessors) };

        Assert.Equal(told, Told(member, options));
    }

    /// <summary>
    /// A getter whose property cannot become an arrow is still checked as an accessor.
    /// </summary>
    /// <param name="member">The property.</param>
    /// <param name="told">The finding.</param>
    [Theory]
    [InlineData("int P { [A] get { return 1; } }", "IDE0027 { return 1; }")]
    [InlineData("int P { get { return 1; } } = 5;", "IDE0027 { return 1; }")]
    [InlineData("int P { readonly get { return 1; } }", "IDE0027 { return 1; }")]
    [InlineData("int P { get { return 1; } private set; }", "IDE0027 { return 1; }")]
    [InlineData("int P { set { F(); } }", "IDE0027 { F(); }")]
    [InlineData("int P {\n#if B\n[A]\n#endif\nget { return 1; } }", "IDE0027 { return 1; }")]
    public void AGetterThatCannotBeThePropertyIsAnAccessor(string member, string told)
    {
        var options = new BodyOptions { Properties = Option("IDE0025", "true"), Accessors = Option("IDE0027", "true") };

        Assert.Equal(told, Told(member, options));
    }

    /// <summary>
    /// A getter too long for the property's one line is left to what is asked of accessors.
    /// </summary>
    [Fact]
    public void AGetterTooLongForThePropertyIsAnAccessor()
    {
        var options = new BodyOptions { Properties = Option("IDE0025", "single"), Accessors = Option("IDE0027", "true") };

        Assert.Equal("IDE0027 { return F(\n1); }", Told("int P { get { return F(\n1); } }", options));
        Assert.Equal("", Told("int P { get => F(\n1); }", options));
    }

    /// <summary>
    /// A property's check that a severity line turns off tells nothing, and still keeps the getter it would convert from
    /// being told. Any other accessor is not kept.
    /// </summary>
    /// <param name="priority">The form still asked of properties.</param>
    /// <param name="accessors">The form asked of accessors.</param>
    /// <param name="member">The property.</param>
    /// <param name="told">The finding.</param>
    [Theory]
    [InlineData("true", "true", "int P { get { return 1; } }", "")]
    [InlineData("true", "false", "int P { get => 1; }", "")]
    [InlineData("true", "true", "int P { get { return 1; } set { F(); } }", "IDE0027 { return 1; }, IDE0027 { F(); }")]
    [InlineData("single", "true", "int P { get { return F(\n1); } }", "IDE0027 { return F(\n1); }")]
    [InlineData("false", "false", "int P { get => 1; }", "IDE0027 => 1;")]
    [InlineData("false", "false", "int P => 1;", "")]
    public void APropertyCheckThatIsTurnedOffStillComesFirst(string priority, string accessors, string member, string told)
    {
        var options = new BodyOptions { PropertyPriority = Option("IDE0025", priority).Choice, Accessors = Option("IDE0027", accessors) };

        Assert.Equal(told, Told(member, options));
    }

    /// <summary>
    /// An indexer follows its own preference and not the one of properties.
    /// </summary>
    [Fact]
    public void AnIndexerHasItsOwnPreference()
    {
        var indexers = new BodyOptions
        {
            Properties = Option("IDE0025", "false"),
            Indexers = Option("IDE0026", "true"),
            Accessors = Option("IDE0027", "true")
        };
        var braces = new BodyOptions { Properties = Option("IDE0025", "true"), Indexers = Option("IDE0026", "false") };
        var turnedOff = new BodyOptions { IndexerPriority = StylePreference.ExpressionBody, Accessors = Option("IDE0027", "true") };

        Assert.Equal("IDE0026 { get { return i; } }", Told("int this[int i] { get { return i; } }", indexers));
        Assert.Equal("IDE0026 => i;", Told("int this[int i] => i;", braces));
        Assert.Equal("", Told("int this[int i] { get { return i; } }", turnedOff));
        Assert.Equal("IDE0027 { return 1; }", Told("int P { get { return 1; } }", turnedOff));
    }

    /// <summary>
    /// Every kind of accessor is checked by itself, in both directions, and one without a body has nothing to check.
    /// </summary>
    /// <param name="accessors">The form asked of accessors.</param>
    /// <param name="member">The declaration.</param>
    /// <param name="told">The findings.</param>
    [Theory]
    [InlineData("true", "int P { get { return F(); } set { G(); } }", "IDE0027 { return F(); }, IDE0027 { G(); }")]
    [InlineData("false", "int P { get => F(); init => G(); }", "IDE0027 => F();, IDE0027 => G();")]
    [InlineData("true", "int P { get => F(); init { G(); } }", "IDE0027 { G(); }")]
    [InlineData("false", "int this[int i] { get { return i; } set => G(); }", "IDE0027 => G();")]
    [InlineData("true", "event A E { add { G(); } remove { G(); H(); } }", "IDE0027 { G(); }")]
    [InlineData("false", "event A E { add => G(); remove => H(); }", "IDE0027 => G();, IDE0027 => H();")]
    [InlineData("true", "int P { get; set; } event A E;", "")]
    public void EveryAccessorIsCheckedByItself(string accessors, string member, string told)
    {
        Assert.Equal(told, Told(member, new BodyOptions { Accessors = Option("IDE0027", accessors) }));
    }

    private static StyleOption Option(string id, string form)
    {
        if(form.Length == 0)
            return null;

        var choice = StylePreference.BlockBody;

        if(form == "true")
            choice = StylePreference.ExpressionBody;

        if(form == "single")
            choice = StylePreference.SingleLineExpressionBody;

        return new StyleOption { Id = id, Choice = choice, HasVisibleSuffix = true };
    }

    private static string Told(string member, BodyOptions options)
    {
        var tree = CSharpSyntaxTree.ParseText("class C { " + member + " }", cancellationToken: TestContext.Current.CancellationToken);
        var model = CSharpCompilation.Create("Sample", new SyntaxTree[] { tree }).GetSemanticModel(tree);
        var project = new ProjectContext(null, null, null, null) { LanguageVersion = new Version(15, 0) };
        var context = new BodyContext(options, project, model);
        var result = new BodyResult();
        var told = new List<string>();

        foreach(var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes())
        {
            PropertyBodies.Check(node, context, result);
        }

        foreach(var option in result.MatchedOptions)
        {
            foreach(var match in result.MatchesOf(option))
            {
                told.Add(option.Id + " " + CodeAt(tree, match.Reach));
            }
        }

        return string.Join(", ", told);
    }

    private static string CodeAt(SyntaxTree tree, SourceSpan span)
    {
        var text = tree.GetText(TestContext.Current.CancellationToken);
        var start = text.Lines[span.StartLine - 1].Start + span.StartColumn - 1;
        var end = text.Lines[span.EndLine - 1].Start + span.EndColumn - 1;

        return text.ToString().Substring(start, end - start);
    }
}