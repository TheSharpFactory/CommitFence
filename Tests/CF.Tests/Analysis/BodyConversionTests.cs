using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The places and the conditions are the ones the SDK shows for IDE0021 to IDE0027, IDE0053 and IDE0061, except that code
/// with an #if in it is left alone. A place is told as the code it covers: what is marked, then what the change replaces.
/// </summary>
public sealed class BodyConversionTests
{
    /// <summary>
    /// Braces are asked for behind every kind of arrow, in a file of no known project.
    /// </summary>
    /// <param name="kind">The node that has the body.</param>
    /// <param name="text">The file.</param>
    /// <param name="location">The code marked.</param>
    /// <param name="reach">The code replaced.</param>
    [Theory]
    [InlineData(SyntaxKind.MethodDeclaration, "class C { int M() => /* a */ 1 /* b */; int N; }", "=> /* a */ 1", "=> /* a */ 1 /* b */;")]
    [InlineData(SyntaxKind.ConstructorDeclaration, "class C { C() : base() => throw new E(); }", "=> throw new E()", "=> throw new E();")]
    [InlineData(SyntaxKind.PropertyDeclaration, "class C { ref int P => ref _p; }", "=> ref _p", "=> ref _p;")]
    [InlineData(SyntaxKind.SetAccessorDeclaration, "class C { int P { get => 1; set => _p = value; } }", "=> _p = value", "=> _p = value;")]
    [InlineData(SyntaxKind.LocalFunctionStatement, "class C { void M() { int F() => 1; F(); } }", "=> 1", "=> 1;")]
    [InlineData(SyntaxKind.SimpleLambdaExpression, "class C { F f = async x => await x; }", "async x =>", "=> await x")]
    public void AnArrowCanBecomeBraces(SyntaxKind kind, string text, string location, string reach)
    {
        Assert.Equal(location + " in " + reach, Told(kind, text, StylePreference.BlockBody, null));
    }

    /// <summary>
    /// An arrow is asked for where one statement holds an expression. The accessors of a property go as a whole when its
    /// getter becomes the property's own arrow.
    /// </summary>
    /// <param name="kind">The node that would have the arrow.</param>
    /// <param name="text">The file.</param>
    /// <param name="location">The code marked.</param>
    /// <param name="reach">The code replaced.</param>
    [Theory]
    [InlineData(SyntaxKind.MethodDeclaration, "class C { ref int M() { return ref _m; /* a */ } int N; }", "return ref _m;", "{ return ref _m; /* a */ }")]
    [InlineData(SyntaxKind.ConversionOperatorDeclaration, "class C { public static implicit operator int(C c) { throw new E(); } }", "throw new E();", "{ throw new E(); }")]
    [InlineData(SyntaxKind.AddAccessorDeclaration, "class C { event A E { add { _e += value; } remove { } } }", "_e += value;", "{ _e += value; }")]
    [InlineData(SyntaxKind.IndexerDeclaration, "class C { int this[int i] { get { return i; } } }", "return i;", "{ get { return i; } }")]
    [InlineData(SyntaxKind.PropertyDeclaration, "class C { int P { get => 1; } }", "=> 1", "{ get => 1; }")]
    [InlineData(SyntaxKind.ParenthesizedLambdaExpression, "class C { F f = () => { G(); }; }", "() =>", "=> { G(); }")]
    public void OneStatementCanBecomeAnArrow(SyntaxKind kind, string text, string location, string reach)
    {
        Assert.Equal(location + " in " + reach, Told(kind, text, StylePreference.ExpressionBody, "7.0"));
    }

    /// <summary>
    /// A body that does nothing, more than one thing, or something no expression can do keeps its braces, as does one that is
    /// not written to its end.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("{ }")]
    [InlineData("{ return; }")]
    [InlineData("{ throw; }")]
    [InlineData("{ F(); G(); }")]
    [InlineData("{ yield return 1; }")]
    [InlineData("{ { return 1; } }")]
    [InlineData("{ return 1;")]
    public void OtherBracesStay(string body)
    {
        Assert.Equal("", Told(SyntaxKind.MethodDeclaration, "class C { object M() " + body, StylePreference.ExpressionBody, "15.0"));
    }

    /// <summary>
    /// A body in the form asked for is left alone, and braces for a property are not a matter of its getter.
    /// </summary>
    [Fact]
    public void ABodyInTheFormAskedForStays()
    {
        Assert.Equal("", Told(SyntaxKind.MethodDeclaration, "class C { int M() { return 1; } }", StylePreference.BlockBody, null));
        Assert.Equal("", Told(SyntaxKind.MethodDeclaration, "class C { int M() => 1; }", StylePreference.ExpressionBody, "15.0"));
        Assert.Equal("", Told(SyntaxKind.SimpleLambdaExpression, "class C { F f = x => x; }", StylePreference.ExpressionBody, "15.0"));
        Assert.Equal("", Told(SyntaxKind.PropertyDeclaration, "class C { int P { get => 1; } }", StylePreference.BlockBody, null));
        Assert.Equal("", Told(SyntaxKind.MethodDeclaration, "abstract class C { abstract int M(); }", StylePreference.BlockBody, null));
    }

    /// <summary>
    /// The one line is that of the expression behind the arrow, not of the braces or the return before it.
    /// </summary>
    /// <param name="kind">The node that would have the arrow.</param>
    /// <param name="member">The declaration.</param>
    /// <param name="fits">Whether the expression is on one line.</param>
    [Theory]
    [InlineData(SyntaxKind.MethodDeclaration, "int M()\r\n{\r\n    // a\r\n    return\r\n        F(1);\r\n}", true)]
    [InlineData(SyntaxKind.MethodDeclaration, "int M() { return F(\r\n    1); }", false)]
    [InlineData(SyntaxKind.MethodDeclaration, "int M() { throw\r\n    new E(); }", false)]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P\r\n{\r\n    get =>\r\n        1;\r\n}", true)]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P { get => F(\r\n    1); }", false)]
    public void OnlyTheExpressionHasToFitOnOneLine(SyntaxKind kind, string member, bool fits)
    {
        var text = "class C { " + member + " }";

        Assert.Equal(fits, Told(kind, text, StylePreference.SingleLineExpressionBody, "7.0").Length != 0);
        Assert.NotEqual("", Told(kind, text, StylePreference.ExpressionBody, "7.0"));
    }

    /// <summary>
    /// An arrow is asked for from the C# that has it on, and never when the project's C# is unknown, not even for a getter
    /// that is an arrow already. Only a lambda has always had one, unless it throws.
    /// </summary>
    /// <param name="kind">The node that would have the arrow.</param>
    /// <param name="member">The declaration.</param>
    /// <param name="versions">The versions it is asked for in, of an unknown one, 5, 6 and 7.</param>
    [Theory]
    [InlineData(SyntaxKind.MethodDeclaration, "int M() { return 1; }", "6.0 7.0")]
    [InlineData(SyntaxKind.MethodDeclaration, "int M() { throw new E(); }", "7.0")]
    [InlineData(SyntaxKind.OperatorDeclaration, "public static C operator -(C c) { return c; }", "6.0 7.0")]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P { get { return 1; } }", "6.0 7.0")]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P { get => 1; }", "6.0 7.0")]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P { get => throw new E(); }", "7.0")]
    [InlineData(SyntaxKind.ConstructorDeclaration, "C() { F(); }", "7.0")]
    [InlineData(SyntaxKind.GetAccessorDeclaration, "int P { get { return 1; } }", "7.0")]
    [InlineData(SyntaxKind.LocalFunctionStatement, "void M() { void F() { G(); } }", "7.0")]
    [InlineData(SyntaxKind.ParenthesizedLambdaExpression, "F f = () => { return 1; };", "unknown 5.0 6.0 7.0")]
    [InlineData(SyntaxKind.ParenthesizedLambdaExpression, "F f = () => { throw new E(); };", "7.0")]
    public void AnArrowIsAskedForOnlyWhereTheLanguageHasIt(SyntaxKind kind, string member, string versions)
    {
        var told = "";

        foreach(var version in new string[] { null, "5.0", "6.0", "7.0" })
        {
            if(Told(kind, "class C { " + member + " }", StylePreference.ExpressionBody, version).Length != 0)
                told += (version == null ? "unknown" : version) + " ";
        }

        Assert.Equal(versions, told.TrimEnd());
    }

    /// <summary>
    /// A body with conditional code in it is left alone in both directions. Other directives, and conditional code around
    /// the body, do not matter.
    /// </summary>
    /// <param name="kind">The node that has the body.</param>
    /// <param name="member">The declaration.</param>
    /// <param name="isDue">Whether the body can change.</param>
    [Theory]
    [InlineData(SyntaxKind.MethodDeclaration, "int M()\n{\n#if A\n    return 0;\n#else\n    return 1;\n#endif\n}", false)]
    [InlineData(SyntaxKind.MethodDeclaration, "int M() =>\n#if A\n    0;\n#else\n    1;\n#endif", false)]
    [InlineData(SyntaxKind.PropertyDeclaration, "int P\n{\n#if A\n    [B]\n#endif\n    get { return 1; }\n}", false)]
    [InlineData(SyntaxKind.MethodDeclaration, "int M()\n{\n#pragma warning disable CS0618\n    return 1;\n#pragma warning restore CS0618\n}", true)]
    [InlineData(SyntaxKind.MethodDeclaration, "int M()\n#if A\n{ return 0; }\n#else\n{ return 1; }\n#endif", true)]
    public void ABodyWithConditionalCodeStays(SyntaxKind kind, string member, bool isDue)
    {
        var form = member.Contains("=>", StringComparison.Ordinal) ? StylePreference.BlockBody : StylePreference.ExpressionBody;

        Assert.Equal(isDue, Told(kind, "class C\n{\n" + member + "\n}\n", form, "15.0").Length != 0);
    }

    /// <summary>
    /// Without a severity in the preference's own value the whole declaration is marked, its attributes included, and the
    /// change still replaces the body alone. A lambda is always marked up to its arrow.
    /// </summary>
    [Fact]
    public void AHiddenSeverityMarksTheWholeDeclaration()
    {
        var option = new StyleOption { Choice = StylePreference.ExpressionBody };

        Assert.Equal(
            "[A] int P { [B] get { return 1; } set { } } in { [B] get { return 1; } set { } }",
            Marked(OwnerIn("class C { [A] int P { [B] get { return 1; } set { } } }", SyntaxKind.PropertyDeclaration), option));
        Assert.Equal(
            "[B] get { return 1; } in { return 1; }",
            Marked(OwnerIn("class C { [A] int P { [B] get { return 1; } set { } } }", SyntaxKind.GetAccessorDeclaration), option));
        Assert.Equal(
            "() => in => { return 1; }",
            Marked(OwnerIn("class C { F f = () => { return 1; }; }", SyntaxKind.ParenthesizedLambdaExpression), option));
    }

    /// <summary>
    /// Lines and columns count from 1 in the file itself, whatever a #line says and with Windows line ends.
    /// </summary>
    [Fact]
    public void ThePlaceIsCountedInTheFile()
    {
        var owner = OwnerIn("#line 90 \"other.cs\"\r\nclass C\r\n{\r\n    int M()\r\n    {\r\n        return F(\r\n            1);\r\n    }\r\n}\r\n", SyntaxKind.MethodDeclaration);
        var match = BodyConversion.MatchAt(owner, BodyOf(owner), Option(StylePreference.ExpressionBody));

        Assert.Equal("6:9-7:16", Written(match.Location));
        Assert.Equal("5:5-8:6", Written(match.Reach));
    }

    /// <summary>
    /// The places found in one file are kept by the check that asked for the change, in the order of the file.
    /// </summary>
    [Fact]
    public void TheResultKeepsThePlacesByCheck()
    {
        var text = "class C\n{\n    int A() { return 1; }\n\n    C() { A(); }\n\n    int B()\n    {\n        return 2;\n    }\n}\n";
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var model = CSharpCompilation.Create("Sample", new SyntaxTree[] { tree }).GetSemanticModel(tree);
        var options = new BodyOptions { Methods = Option(StylePreference.ExpressionBody), Constructors = Option(StylePreference.ExpressionBody) };
        var project = new ProjectContext(null, null, null, null) { LanguageVersion = new Version(7, 0) };
        var context = new BodyContext(options, project, model);
        var result = new BodyResult();

        foreach(var node in context.Model.SyntaxTree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes())
        {
            if(node is BaseMethodDeclarationSyntax)
            {
                var option = node is ConstructorDeclarationSyntax ? context.Options.Constructors : context.Options.Methods;

                Assert.True(BodyConversion.IsDue(node, BodyOf(node), option.Choice, context.Project));
                result.Add(option, BodyConversion.MatchAt(node, BodyOf(node), option));
            }
        }

        Assert.Equal(2, result.MatchedOptions.Count);
        Assert.Equal("3:15-3:24 in 3:13-3:26, 9:9-9:18 in 8:5-10:6", Places(result.MatchesOf(options.Methods)));
        Assert.Equal("5:11-5:15 in 5:9-5:17", Places(result.MatchesOf(options.Constructors)));
    }

    private static string Told(SyntaxKind kind, string text, StylePreference form, string version)
    {
        var owner = OwnerIn(text, kind);
        var project = version == null ? null : new ProjectContext(null, null, null, null) { LanguageVersion = Version.Parse(version) };

        return BodyConversion.IsDue(owner, BodyOf(owner), form, project) ? Marked(owner, Option(form)) : "";
    }

    private static string Marked(SyntaxNode owner, StyleOption option)
    {
        var match = BodyConversion.MatchAt(owner, BodyOf(owner), option);

        return CodeAt(owner.SyntaxTree, match.Location) + " in " + CodeAt(owner.SyntaxTree, match.Reach);
    }

    private static StyleOption Option(StylePreference form)
    {
        return new StyleOption { Choice = form, HasVisibleSuffix = true };
    }

    private static SyntaxNode OwnerIn(string text, SyntaxKind kind)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);

        foreach(var node in tree.GetRoot(TestContext.Current.CancellationToken).DescendantNodes())
        {
            if(node.IsKind(kind))
                return node;
        }

        throw new ArgumentException("The file has no such node.", nameof(kind));
    }

    private static SyntaxNode BodyOf(SyntaxNode owner)
    {
        if(owner is LambdaExpressionSyntax lambda)
            return lambda.Body;

        if(owner is BasePropertyDeclarationSyntax property && property.AccessorList != null)
            return BodyOf(property.AccessorList.Accessors[0]);

        foreach(var child in owner.ChildNodes())
        {
            if(child is BlockSyntax || child is ArrowExpressionClauseSyntax)
                return child;
        }

        return null;
    }

    private static string CodeAt(SyntaxTree tree, SourceSpan span)
    {
        var text = tree.GetText(TestContext.Current.CancellationToken);
        var start = text.Lines[span.StartLine - 1].Start + span.StartColumn - 1;
        var end = text.Lines[span.EndLine - 1].Start + span.EndColumn - 1;

        return text.ToString().Substring(start, end - start);
    }

    private static string Places(IReadOnlyList<StyleMatch> matches)
    {
        var places = new List<string>();

        foreach(var match in matches)
        {
            places.Add(Written(match.Location) + " in " + Written(match.Reach));
        }

        return string.Join(", ", places);
    }

    private static string Written(SourceSpan span)
    {
        return span.StartLine + ":" + span.StartColumn + "-" + span.EndLine + ":" + span.EndColumn;
    }
}