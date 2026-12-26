using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// IDE0053 in both directions, on code the compiler binds against the installed .NET. An answer names the lambdas that are
/// to change by what is marked and what is replaced, and ends in "?" when one was left alone because the file does not tell
/// enough.
/// </summary>
public sealed class LambdaBodiesTests
{
    private static readonly IReadOnlyList<MetadataReference> _references = LoadReferences();

    /// <summary>
    /// The members the samples use. Take has a Func and an Action, Only has the Action alone.
    /// </summary>
    private static string Members { get; } = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading.Tasks;

        public class Api
        {
            public static int Next() { return 1; }
            public static void Go() { }
            public static Task<int> NextAsync() { return Task.FromResult(1); }
            public static void Take(Action work) { }
            public static void Take(Func<int> work) { }
            public static void TakeAsync(Func<Task> work) { }
            public static void TakeAsync(Func<Task<int>> work) { }
            public static void Pair(Func<int> work, object other) { }
            public static void Pair(Action work, string other) { }
            public static void Outer(Func<Action> work) { }
            public static void Outer(Func<Func<int>> work) { }
            public static void Only(Action work) { }
            public static void All(Delegate[] works) { }
            public static T Infer<T>(Func<T> work) { return work(); }
            public static void Tree(Expression<Func<int>> tree) { }
            public static void Tree(Expression<Func<Func<int>>> tree) { }
        }

        public class Taker
        {
            public Taker(Action work) { }
            public Taker(Func<int> work) { }
        }

        public class Works : List<Action>
        {
            public void Add(Func<int> work) { }
        }

        public partial class Part
        {
            public static void Take(Action work) { }
            public static void Pick(Func<int> work, object other) { }
            public void Each(Action<int> work) { }
            public void Save(object value) { }
            public static void Go() { }
        }

        public static class Extensions
        {
            public static void Added(this List<int> list, Action work) { }
        }

        """;

    /// <summary>
    /// The other part of the partial class of <see cref="Members" />, as another file of the project would have it.
    /// </summary>
    private static string OtherPart { get; } = """
        using System;
        using System.Linq.Expressions;

        public partial class Part
        {
            public static void Take(Func<int> work) { }
            public static void Pick(Expression<Func<int>> work, string other) { }
        }
        """;

    private static string ActionOperator { get; } = "public static C operator +(C c, Action work) { return c; } ";
    private static string FuncOperator { get; } = "public static C operator +(C c, Func<int> work) { return c; } ";

    /// <summary>
    /// Where the delegate is written in the code, or a call can only choose what it chose, the braces go. What the
    /// expression gives does not matter then, not even when its method is in a file that is not there.
    /// </summary>
    /// <param name="code">The statements.</param>
    /// <param name="expected">The place marked and the code replaced.</param>
    [Theory]
    [InlineData("Action a = () => { Api.Next(); };", "() => in => { Api.Next(); }")]
    [InlineData("Action a = () => { Elsewhere.Next(); };", "() => in => { Elsewhere.Next(); }")]
    [InlineData("Func<int, int> a = x => { return x + 1; };", "x => in => { return x + 1; }")]
    [InlineData("Func<Task> a = async () => { await Api.NextAsync(); };", "async () => in => { await Api.NextAsync(); }")]
    [InlineData("Func<int> a = () => { throw new Exception(); };", "() => in => { throw new Exception(); }")]
    [InlineData("var a = (Action)(() => { Api.Next(); });", "() => in => { Api.Next(); }")]
    [InlineData("AppDomain.CurrentDomain.ProcessExit += (sender, e) => { Api.Next(); };", "(sender, e) => in => { Api.Next(); }")]
    [InlineData("Api.Only(() => { Api.Next(); });", "() => in => { Api.Next(); }")]
    [InlineData("new List<int>().ForEach(x => { Api.Next(); });", "x => in => { Api.Next(); }")]
    [InlineData("Api.Take(() => { Api.Go(); });", "() => in => { Api.Go(); }")]
    [InlineData("Api.Take(() => { return Api.Next(); });", "() => in => { return Api.Next(); }")]
    [InlineData("Task.Run(() => { Api.Go(); });", "() => in => { Api.Go(); }")]
    [InlineData("var a = Api.Infer(() => { return 1; });", "() => in => { return 1; }")]
    [InlineData("var a = () => { Api.Go(); };", "() => in => { Api.Go(); }")]
    [InlineData("var a = () => { return Api.Next(); };", "() => in => { return Api.Next(); }")]
    [InlineData("var a = new List<Action> { () => { Api.Next(); } };", "() => in => { Api.Next(); }")]
    [InlineData("List<Action> a = [() => { Api.Next(); }];", "() => in => { Api.Next(); }")]
    [InlineData("Delegate[] a = new[] { () => { Api.Go(); } };", "() => in => { Api.Go(); }")]
    [InlineData("Action a = null; Api.All(new[] { a, () => { Api.Next(); } });", "() => in => { Api.Next(); }")]
    [InlineData("List<int> a = null; a?.ForEach(x => { Api.Next(); });", "x => in => { Api.Next(); }")]
    [InlineData("List<int> a = null; Api.Take(() => { a?.Clear(); });", "() => in => { a?.Clear(); }")]
    [InlineData("Lazy<List<int>> a = null; var b = () => { a?.Value?.Clear(); };", "() => in => { a?.Value?.Clear(); }")]
    public void BracesGoWhereNothingElseChanges(string code, string expected)
    {
        Assert.Equal(expected, Told(StylePreference.ExpressionBody, code));
    }

    /// <summary>
    /// A statement whose expression has a value would turn the lambda into a Func: for another overload, for none, or for
    /// the variable it is kept in. That is known, so nothing is said.
    /// </summary>
    /// <param name="code">The statements.</param>
    [Theory]
    [InlineData("var n = 0; Api.Take(() => { n = 1; });")]
    [InlineData("Api.Take(() => { Api.Next(); });")]
    [InlineData("Task.Run(() => { Api.Next(); });")]
    [InlineData("Api.TakeAsync(async () => { await Api.NextAsync(); });")]
    [InlineData("Api.Pair(() => { return Api.Next(); }, \"s\");")]
    [InlineData("var a = new Taker(() => { Api.Next(); });")]
    [InlineData("var a = new Works { () => { Api.Next(); } };")]
    [InlineData("Api.Outer(() => () => { Api.Next(); });")]
    [InlineData("Api.Take(() => { Api.Outer(() => () => { Api.Next(); }); Api.Go(); });")]
    [InlineData("var a = () => { Api.Next(); };")]
    [InlineData("var a = new[] { () => { Api.Next(); } };")]
    [InlineData("Delegate[] a = new[] { () => { Api.Next(); } };")]
    [InlineData("Delegate[] a; a = new[] { () => { Api.Next(); } };")]
    [InlineData("Api.All(new[] { () => { Api.Next(); } });")]
    [InlineData("Delegate a = () => { Api.Next(); };")]
    [InlineData("var a = () => { throw new Exception(); };")]
    public void BracesStayWhereTheLambdaWouldGiveAValue(string code)
    {
        Assert.Equal("", Told(StylePreference.ExpressionBody, code));
    }

    /// <summary>
    /// Braces go around an expression whether or not it gives a value.
    /// </summary>
    /// <param name="code">The statements.</param>
    /// <param name="expected">The place marked and the code replaced.</param>
    [Theory]
    [InlineData("Func<int, int> a = x => x + 1;", "x => in => x + 1")]
    [InlineData("Action a = () => Elsewhere.Next();", "() => in => Elsewhere.Next()")]
    [InlineData("Func<Task<int>> a = async () => await Api.NextAsync();", "async () => in => await Api.NextAsync()")]
    [InlineData("var a = () => Api.Next();", "() => in => Api.Next()")]
    [InlineData("Api.Take(() => Api.Next());", "() => in => Api.Next()")]
    [InlineData("Api.Outer(() => () => Api.Next());", "() => in => () => Api.Next(); () => in => Api.Next()")]
    [InlineData("var a = new Works { () => Api.Next() };", "() => in => Api.Next()")]
    [InlineData("List<int> a = null; a?.ForEach(x => Api.Go());", "x => in => Api.Go()")]
    [InlineData("Dictionary<int, List<int>> a = null; a?[0]?.ForEach(x => Api.Go());", "x => in => Api.Go()")]
    public void BracesAreAskedForBehindAnArrow(string code, string expected)
    {
        Assert.Equal(expected, Told(StylePreference.BlockBody, code));
    }

    /// <summary>
    /// No lambda in an expression tree can have braces, not even one that becomes a delegate, and a query of a queryable
    /// source is made of such trees. Braces further out show that there is no tree.
    /// </summary>
    [Fact]
    public void AnExpressionTreeIsLeftAlone()
    {
        Assert.Equal("", Told(StylePreference.BlockBody, "Expression<Func<int>> a = () => 1;"));
        Assert.Equal("", Told(StylePreference.BlockBody, "Api.Tree(() => () => 1);"));
        Assert.Equal("", Told(StylePreference.BlockBody, "Expression<Func<List<int>, bool>> a = list => list.Exists(x => x > 1);"));
        Assert.Equal("", Told(StylePreference.BlockBody, "Expression<Func<object>> a = () => (Func<int>)(() => 1);"));
        Assert.Equal("", Told(StylePreference.BlockBody, "var a = from list in new List<List<int>>().AsQueryable() where list.Exists(x => x > 1) select list;"));
        Assert.Equal("() => in => 1", Told(StylePreference.BlockBody, "Action a = () => { Func<int> b = () => 1; b(); };"));
    }

    /// <summary>
    /// A file on its own does not show the overloads in the other parts of a partial class or in other extensions, so a call
    /// of those proves nothing in either direction, and neither does an outer call of that kind.
    /// </summary>
    /// <param name="form">The form asked for.</param>
    /// <param name="code">The statements.</param>
    [Theory]
    [InlineData("block", "Part.Pick(() => 1, \"s\");")]
    [InlineData("block", "var n = 0; Part.Take(() => n = 1);")]
    [InlineData("block", "Part.Pick(() => new List<int>().FindIndex((int x) => x > 1), \"s\");")]
    [InlineData("block", "new List<int>().Added(() => Api.Go());")]
    [InlineData("block", "new Part()?.Each(x => Api.Go());")]
    [InlineData("block", "new List<int>()?.Added(() => Api.Go());")]
    [InlineData("block", "var a = from x in new List<int>() where new List<int>().Exists(y => y > x) select x;")]
    [InlineData("expression", "var n = 0; Part.Take(() => { n = 1; });")]
    [InlineData("expression", "new List<int>().Added(() => { Api.Go(); });")]
    [InlineData("expression", "Api.Take(() => { Part.Go(); });")]
    [InlineData("expression", "var a = () => { Part.Go(); };")]
    [InlineData("expression", "Lazy<Part> a = null; var b = () => { a?.Value?.Save(1); };")]
    [InlineData("expression", "Lazy<Lazy<Part>> a = null; var b = () => { a?.Value?.Value?.Save(1); };")]
    public void AnOverloadCanBeInAnotherFile(string form, string code)
    {
        Assert.Equal("?", Told(form == "block" ? StylePreference.BlockBody : StylePreference.ExpressionBody, code));
    }

    /// <summary>
    /// With the other part there, a change that is now seen to be wrong is passed over in silence, while a call that comes out
    /// the same is still not proven.
    /// </summary>
    [Fact]
    public void TheOtherPartShowsWhatChanges()
    {
        Assert.Equal("", Told(StylePreference.BlockBody, "Part.Pick(() => 1, \"s\");", OtherPart));
        Assert.Equal("", Told(StylePreference.ExpressionBody, "var n = 0; Part.Take(() => { n = 1; });", OtherPart));
        Assert.Equal("?", Told(StylePreference.BlockBody, "var n = 0; Part.Take(() => n = 1);", OtherPart));
    }

    /// <summary>
    /// A type or a method the model does not know leaves the lambda alone.
    /// </summary>
    /// <param name="code">The statements.</param>
    [Theory]
    [InlineData("Elsewhere.Take(() => { Api.Next(); });")]
    [InlineData("Missing a = null; a?.Take(() => { Api.Next(); });")]
    [InlineData("Missing a = () => { Api.Next(); };")]
    [InlineData("Func<Missing> a = () => { return null; };")]
    [InlineData("Api.Take(() => { Elsewhere.Next(); });")]
    [InlineData("var a = () => { Elsewhere.Next(); };")]
    public void WhatIsNotKnownIsLeftAlone(string code)
    {
        Assert.Equal("?", Told(StylePreference.ExpressionBody, code));
    }

    /// <summary>
    /// A name on its own is looked up in the class around it, whose other parts can hold more overloads; one on the base
    /// class is not. An override is chosen among the overloads of the class that declared it.
    /// </summary>
    [Fact]
    public void ANameIsLookedUpInItsOwnClass()
    {
        var body = " class C : Api { void M() { Only(() => { Next(); }); } }";

        Assert.Equal("() => in => { Next(); }", ToldOf(StylePreference.ExpressionBody, body));
        Assert.Equal("?", ToldOf(StylePreference.ExpressionBody, "partial" + body));
        Assert.Equal("() => in => { Next(); }", ToldOf(StylePreference.ExpressionBody, "partial class C : Api { void M() { Api.Only(() => { Next(); }); } }"));
        Assert.Equal("?", ToldOf(StylePreference.BlockBody, "partial class A { public virtual void Run(Action work) { } } class B : A { public override void Run(Action work) { } void M() { Run(() => Api.Go()); } }"));
    }

    /// <summary>
    /// A lambda outside a method is bound with its initializer.
    /// </summary>
    [Fact]
    public void AnInitializerIsBoundToo()
    {
        Assert.Equal("() => in => { Api.Go(); }", ToldOf(StylePreference.ExpressionBody, "class C { Taker _a = new Taker(() => { Api.Go(); }); }"));
        Assert.Equal("", ToldOf(StylePreference.ExpressionBody, "class C { Taker _a = new Taker(() => { Api.Next(); }); }"));
        Assert.Equal("", ToldOf(StylePreference.ExpressionBody, "class C { Taker A { get; } = new Taker(() => { Api.Next(); }); }"));
        Assert.Equal("", ToldOf(StylePreference.ExpressionBody, "class C { Taker A => new Taker(() => { Api.Next(); }); }"));
        Assert.Equal("() => in => { Api.Go(); }", ToldOf(StylePreference.ExpressionBody, "class C : Taker { C() : base(() => { Api.Go(); }) { } }"));
        Assert.Equal("", ToldOf(StylePreference.ExpressionBody, "class C : Taker { C() : base(() => { Api.Next(); }) { } }"));
    }

    /// <summary>
    /// An operator chooses among its overloads by the lambda too: behind the arrow the assignment has a value, so the one
    /// that takes a Func would run instead. That is known, so nothing is said.
    /// </summary>
    /// <param name="statement">What is done with the lambda.</param>
    [Theory]
    [InlineData("C a = this + (() => { n = 1; });")]
    [InlineData("var a = this; a += () => { n = 1; };")]
    public void BracesStayWhereAnotherOperatorWouldBeChosen(string statement)
    {
        Assert.Equal("", ToldOf(StylePreference.ExpressionBody, "class C { " + ActionOperator + FuncOperator + "void M() { var n = 0; " + statement + " } }"));
    }

    /// <summary>
    /// The only overload of a whole type stays the choice. Another part of a partial type can hold more overloads, or the
    /// operator itself.
    /// </summary>
    /// <param name="statement">What is done with the lambda.</param>
    [Theory]
    [InlineData("C a = this + (() => { n = 1; });")]
    [InlineData("var a = this; a += () => { n = 1; };")]
    public void TheOnlyOperatorIsKnownInAWholeType(string statement)
    {
        var method = "void M() { var n = 0; " + statement + " } }";

        Assert.Equal("() => in => { n = 1; }", ToldOf(StylePreference.ExpressionBody, "class C { " + ActionOperator + method));
        Assert.Equal("?", ToldOf(StylePreference.ExpressionBody, "partial class C { " + ActionOperator + method));
        Assert.Equal("?", ToldOf(StylePreference.ExpressionBody, "partial class C { " + method));
    }

    /// <summary>
    /// An assignment takes an instance operator of a base type before a static one, and another part of that base can hold
    /// it. With that part there the change is known to be wrong, and nothing is said. Without an assignment the static
    /// operator is the only kind there is.
    /// </summary>
    [Fact]
    public void AnAssignmentLooksForAnOperatorInEveryBaseType()
    {
        var option = new StyleOption { Choice = StylePreference.ExpressionBody, HasVisibleSuffix = true };
        var derived = "class C : B { " + ActionOperator + "void M() { var n = 0; ";
        var assignment = derived + "var a = this; a += () => { n = 1; }; } }";
        var otherPart = "partial class B { public void operator +=(System.Func<int> work) { } }";

        Assert.Equal("?", Found(option, "partial class B { } " + assignment, null));
        Assert.Equal("", Found(option, "partial class B { } " + assignment, otherPart));
        Assert.Equal("?", Found(option, "class B : Missing { } " + assignment, null));
        Assert.Equal("() => in => { n = 1; }", Found(option, "class B { } " + assignment, null));
        Assert.Equal("() => in => { n = 1; }", Found(option, "partial class B { } " + derived + "C a = this + (() => { n = 1; }); } }", null));
    }

    /// <summary>
    /// The operator that combines two delegates is not one of a type's own, so the lambda stays what the other side is.
    /// </summary>
    /// <param name="code">The statements.</param>
    [Theory]
    [InlineData("Action a = null; Action b = a + (() => { Api.Next(); });")]
    [InlineData("Action a = null; a += () => { Api.Next(); };")]
    [InlineData("Action a = null; var b = (a ?? (() => { Api.Next(); })) == null;")]
    public void DelegatesAreCombinedAsBefore(string code)
    {
        Assert.Equal("() => in => { Api.Next(); }", Told(StylePreference.ExpressionBody, code));
    }

    /// <summary>
    /// As in the SDK, the two sides of a condition are left alone. So is everything while the check is off, whatever the
    /// file could tell.
    /// </summary>
    [Fact]
    public void AConditionAndACheckThatIsOffSayNothing()
    {
        Assert.Equal("", Told(StylePreference.ExpressionBody, "Action a = DateTime.Now.Year > 1 ? () => { Api.Go(); } : (() => { Missing.Go(); });"));
        Assert.Equal("", Told(StylePreference.BlockBody, "Func<int> a = DateTime.Now.Year > 1 ? () => 1 : null;"));
        Assert.Equal("", Found(null, "class C { void M() { Missing.Take(() => { Api.Go(); }); } }", null));
    }

    private static string Told(StylePreference form, string code)
    {
        return Told(form, code, null);
    }

    private static string Told(StylePreference form, string code, string otherFile)
    {
        return Found(new StyleOption { Choice = form, HasVisibleSuffix = true }, "class C { void M() { " + code + " } }", otherFile);
    }

    private static string ToldOf(StylePreference form, string type)
    {
        return Found(new StyleOption { Choice = form, HasVisibleSuffix = true }, type, null);
    }

    private static string Found(StyleOption option, string type, string otherFile)
    {
        var token = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(Members + type, cancellationToken: token);
        var trees = new List<SyntaxTree> { tree };

        if(otherFile != null)
            trees.Add(CSharpSyntaxTree.ParseText(otherFile, cancellationToken: token));

        var compilation = CSharpCompilation.Create("Sample", trees, _references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var project = new ProjectContext(null, null, null, null) { LanguageVersion = new Version(15, 0) };
        var context = new BodyContext(new BodyOptions { Lambdas = option }, project, compilation.GetSemanticModel(tree));
        var result = new BodyResult();

        foreach(var node in tree.GetRoot(token).DescendantNodes())
        {
            LambdaBodies.Check(node, context, result);
        }

        return Written(tree, result);
    }

    private static string Written(SyntaxTree tree, BodyResult result)
    {
        var places = new List<string>();

        foreach(var option in result.MatchedOptions)
        {
            foreach(var match in result.MatchesOf(option))
            {
                places.Add(CodeAt(tree, match.Location) + " in " + CodeAt(tree, match.Reach));
            }
        }

        return string.Join("; ", places) + (result.MissingBinding ? "?" : "");
    }

    private static string CodeAt(SyntaxTree tree, SourceSpan span)
    {
        var text = tree.GetText(TestContext.Current.CancellationToken);
        var start = text.Lines[span.StartLine - 1].Start + span.StartColumn - 1;
        var end = text.Lines[span.EndLine - 1].Start + span.EndColumn - 1;

        return text.ToString().Substring(start, end - start);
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