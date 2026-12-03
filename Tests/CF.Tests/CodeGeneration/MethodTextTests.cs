using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for methods, constructors and finalizers (the middle of Members.cs). Every method here that
/// takes more than four parameters is called with a different text in every position.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class MethodTextTests
{
    /// <summary>
    /// An open method writes the declaration and a block; the constraints go on their own line one level deeper.
    /// </summary>
    [Fact]
    public void AnOpenMethodWritesTheDeclarationAndABlock()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenMethod("public static", "int", "Count", "string text, int start");
        CSharpFile.CloseBlock();
        CSharpFile.OpenMethod(new MethodHead
        {
            Modifiers = "internal",
            ReturnType = "TItem",
            Name = "Find<TItem>",
            Parameters = "string key",
            Constraints = "where TItem : class"
        });
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "public static int Count(string text, int start)",
            "{",
            "}",
            "internal TItem Find<TItem>(string key)",
            "    where TItem : class",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Null or empty modifiers, parameters and constraints write nothing.
    /// </summary>
    [Fact]
    public void NullOrEmptyModifiersParametersAndConstraintsWriteNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenMethod(new MethodHead
        {
            Modifiers = null,
            ReturnType = "void",
            Name = "Run",
            Parameters = null,
            Constraints = null
        });
        CSharpFile.CloseBlock();
        CSharpFile.OpenMethod(new MethodHead
        {
            Modifiers = string.Empty,
            ReturnType = "bool",
            Name = "Check",
            Parameters = string.Empty,
            Constraints = string.Empty
        });
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines("void Run()", "{", "}", "bool Check()", "{", "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method with an expression body writes an arrow and the expression after the parentheses, or after the constraints.
    /// </summary>
    [Fact]
    public void AMethodWithAnExpressionBodyWritesAnArrowAfterTheParenthesesOrTheConstraints()
    {
        CSharpFile.Start(4);
        CSharpFile.ExpressionMethod(new MethodHead
        {
            Modifiers = "public",
            ReturnType = "int",
            Name = "Twice",
            Parameters = "int n",
            Constraints = null
        }, "n * 2");
        CSharpFile.ExpressionMethod(new MethodHead
        {
            Modifiers = "internal static",
            ReturnType = "Task<int>",
            Name = "CountAsync<T>",
            Parameters = "T source",
            Constraints = "where T : class"
        }, "source.Length;");

        var expected = ExpectedText.Lines(
            "public int Twice(int n) => n * 2;",
            "internal static Task<int> CountAsync<T>(T source)",
            "    where T : class => source.Length;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method without a body ends in a semicolon, after its constraints when it has any.
    /// </summary>
    [Fact]
    public void AMethodWithoutABodyEndsInASemicolonAfterItsConstraints()
    {
        CSharpFile.Start(4);
        CSharpFile.MethodSignature("public abstract", "string", "Describe", "int level");
        CSharpFile.MethodSignature(new MethodHead
        {
            Modifiers = "static extern",
            ReturnType = "void",
            Name = "Hook<TValue>",
            Parameters = "TValue value",
            Constraints = "where TValue : struct"
        });

        var expected = ExpectedText.Lines(
            "public abstract string Describe(int level);",
            "static extern void Hook<TValue>(TValue value)",
            "    where TValue : struct;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An open constructor writes the declaration, the initializer on its own line after a colon, and a block.
    /// </summary>
    [Fact]
    public void AnOpenConstructorWritesTheInitializerOnItsOwnLine()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenConstructor("public", "Account", "string id, int owner", "base(id)");
        CSharpFile.CloseBlock();
        CSharpFile.OpenConstructor("static", "Registry", string.Empty);
        CSharpFile.CloseBlock();
        CSharpFile.OpenConstructor(null, "Plain", null, "this(0)");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "public Account(string id, int owner)",
            "    : base(id)",
            "{",
            "}",
            "static Registry()",
            "{",
            "}",
            "Plain()",
            "    : this(0)",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor with an expression body writes an arrow and the expression.
    /// </summary>
    [Fact]
    public void AConstructorWithAnExpressionBodyWritesAnArrowAndTheExpression()
    {
        CSharpFile.Start(4);
        CSharpFile.ExpressionConstructor("internal", "Counter", "int start", "_value = start");

        Assert.Equal(ExpectedText.Lines("internal Counter(int start) => _value = start;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A finalizer writes a tilde and the name of the type.
    /// </summary>
    [Fact]
    public void AFinalizerWritesATildeAndTheNameOfTheType()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenFinalizer("Handle");
        CSharpFile.CloseBlock();

        Assert.Equal(ExpectedText.Lines("~Handle()", "{", "}"), CSharpFile.ToString());
    }
}