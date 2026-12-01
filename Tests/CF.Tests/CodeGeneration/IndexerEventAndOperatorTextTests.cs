using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for indexers, events and operators (the end of Members.cs). Every method here that takes
/// more than four parameters is called with a different text in every position.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class IndexerEventAndOperatorTextTests
{
    /// <summary>
    /// An indexer opens a block, has an expression body, or has no body.
    /// </summary>
    [Fact]
    public void AnIndexerOpensABlockHasAnExpressionBodyOrHasNoBody()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenIndexer("public", "string", "int index");
        CSharpFile.CloseBlock();
        CSharpFile.ExpressionIndexer("internal", "int", "string key", "_map[key];");
        CSharpFile.IndexerSignature("protected", "char", "long at", "get; set;");

        var expected = ExpectedText.Lines(
            "public string this[int index]",
            "{",
            "}",
            "internal int this[string key] => _map[key];",
            "protected char this[long at] { get; set; }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A field-like event writes the event keyword, and an event with accessors opens a block.
    /// </summary>
    [Fact]
    public void AnEventWritesTheEventKeywordAndOpensABlockForItsAccessors()
    {
        CSharpFile.Start(4);
        CSharpFile.Event("public", "EventHandler", "Changed");
        CSharpFile.OpenEvent("internal", "Action<int>", "Moved");
        CSharpFile.Add("_handler += value");
        CSharpFile.Remove("_handler -= value;");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "public event EventHandler Changed;",
            "internal event Action<int> Moved",
            "{",
            "    add => _handler += value;",
            "    remove => _handler -= value;",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The event accessors that have a body write their keyword and open a block.
    /// </summary>
    [Fact]
    public void EventAccessorsWithABodyWriteTheirKeywordAndOpenABlock()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenEvent("private", "Action", "Fired");
        CSharpFile.OpenAdd();
        CSharpFile.Line("_fired += value");
        CSharpFile.CloseBlock();
        CSharpFile.OpenRemove();
        CSharpFile.Line("_fired -= value");
        CSharpFile.CloseBlock();
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines(
            "private event Action Fired",
            "{",
            "    add",
            "    {",
            "        _fired += value;",
            "    }",
            "    remove",
            "    {",
            "        _fired -= value;",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An operator writes the operator keyword and the sign; it opens a block, has an expression body, or has no body.
    /// </summary>
    [Fact]
    public void AnOperatorWritesTheOperatorKeywordAndTheSign()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenOperator("public static", "Money", "+", "Money left, Money right");
        CSharpFile.CloseBlock();
        CSharpFile.ExpressionOperator(new OperatorHead
        {
            Modifiers = "internal static",
            Before = "bool",
            Operator = "==",
            Parameters = "Money first, Money second"
        }, "first.Value == second.Value;");
        CSharpFile.OperatorSignature("static abstract", "TSelf", "-", "TSelf x, TSelf y");

        var expected = ExpectedText.Lines(
            "public static Money operator +(Money left, Money right)",
            "{",
            "}",
            "internal static bool operator ==(Money first, Money second) => first.Value == second.Value;",
            "static abstract TSelf operator -(TSelf x, TSelf y);");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A conversion operator writes its kind, the operator keyword and the target type; it opens a block or has an expression
    /// body.
    /// </summary>
    [Fact]
    public void AConversionWritesItsKindTheOperatorKeywordAndTheTargetType()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenConversion("public static", "implicit", "decimal", "Money value");
        CSharpFile.CloseBlock();
        CSharpFile.ExpressionConversion(new OperatorHead
        {
            Modifiers = "internal static",
            Before = "explicit",
            Operator = "int",
            Parameters = "Money amount"
        }, "(int)amount.Value");

        var expected = ExpectedText.Lines(
            "public static implicit operator decimal(Money value)",
            "{",
            "}",
            "internal static explicit operator int(Money amount) => (int)amount.Value;");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}