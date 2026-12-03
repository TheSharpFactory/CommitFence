using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for fields, constants and properties (the first parts of Members.cs).
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class FieldAndPropertyTextTests
{
    /// <summary>
    /// A field is its modifiers, type and name; null or empty modifiers write nothing before the type.
    /// </summary>
    [Fact]
    public void AFieldIsItsModifiersItsTypeAndItsName()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.Field("private readonly", "int", "_count");
        CSharpFile.Field(null, "string", "_label");
        CSharpFile.Field(string.Empty, "bool", "_ready");

        var expected = ExpectedText.Lines(
            "    private readonly int _count;",
            "    string _label;",
            "    bool _ready;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A field with an initial value writes it after an equals sign, with the semicolon rule.
    /// </summary>
    [Fact]
    public void AFieldWithAnInitialValueWritesItAfterAnEqualsSign()
    {
        CSharpFile.Start(4);
        CSharpFile.Field("public", "int", "Max", "10");
        CSharpFile.Field("static", "string", "Name", "\"x\";");

        var expected = ExpectedText.Lines("public int Max = 10;", "static string Name = \"x\";");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A constant writes the const keyword after its modifiers, with the semicolon rule.
    /// </summary>
    [Fact]
    public void AConstantWritesTheConstKeywordAfterItsModifiers()
    {
        CSharpFile.Start(4);
        CSharpFile.Const("public", "int", "Size", "10");
        CSharpFile.Const(string.Empty, "string", "Label", "\"lbl\"");
        CSharpFile.Const("private", "long", "Big", "9L;");

        var expected = ExpectedText.Lines(
            "public const int Size = 10;",
            "const string Label = \"lbl\";",
            "private const long Big = 9L;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An auto property is get and set unless the accessors are given, and an initial value follows the closing brace.
    /// </summary>
    [Fact]
    public void AnAutoPropertyIsGetAndSetUnlessTheAccessorsAreGiven()
    {
        CSharpFile.Start(4);
        CSharpFile.AutoProperty("public", "int", "Count");
        CSharpFile.AutoProperty("public", "string", "Id", "get; init;");
        CSharpFile.AutoProperty(new PropertyHead
        {
            Modifiers = "internal",
            Type = "List<int>",
            Name = "Items",
            Accessors = "get;"
        }, "new List<int>()");
        CSharpFile.AutoProperty(new PropertyHead
        {
            Modifiers = null,
            Type = "bool",
            Name = "Flag",
            Accessors = "get; private set;"
        }, "true;");

        var expected = ExpectedText.Lines(
            "public int Count { get; set; }",
            "public string Id { get; init; }",
            "internal List<int> Items { get; } = new List<int>();",
            "bool Flag { get; private set; } = true;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A property with an expression body writes an arrow and the expression.
    /// </summary>
    [Fact]
    public void APropertyWithAnExpressionBodyWritesAnArrowAndTheExpression()
    {
        CSharpFile.Start(4);
        CSharpFile.ExpressionProperty("public", "int", "Total", "_first + _second");

        Assert.Equal(ExpectedText.Lines("public int Total => _first + _second;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A property with accessors of its own opens a block that holds expression-bodied accessors.
    /// </summary>
    [Fact]
    public void APropertyWithExpressionBodiedAccessorsOpensABlock()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenProperty("public", "string", "Name");
        CSharpFile.Get("_name");
        CSharpFile.Set("_name = value");
        CSharpFile.Init("_name = value;");
        CSharpFile.Accessor("private set", "_hidden = value");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "public string Name",
            "{",
            "    get => _name;",
            "    set => _name = value;",
            "    init => _name = value;",
            "    private set => _hidden = value;",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The accessors that have a body write their keyword and open a block.
    /// </summary>
    [Fact]
    public void AccessorsWithABodyWriteTheirKeywordAndOpenABlock()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenProperty("protected", "int", "Level");
        CSharpFile.OpenGet();
        CSharpFile.Return("_level");
        CSharpFile.CloseBlock();
        CSharpFile.OpenSet();
        CSharpFile.Line("_level = value");
        CSharpFile.CloseBlock();
        CSharpFile.OpenInit();
        CSharpFile.Line("_start = value");
        CSharpFile.CloseBlock();
        CSharpFile.OpenAccessor("protected set");
        CSharpFile.Line("_other = value");
        CSharpFile.CloseBlock();
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "protected int Level",
            "{",
            "    get",
            "    {",
            "        return _level;",
            "    }",
            "    set",
            "    {",
            "        _level = value;",
            "    }",
            "    init",
            "    {",
            "        _start = value;",
            "    }",
            "    protected set",
            "    {",
            "        _other = value;",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}