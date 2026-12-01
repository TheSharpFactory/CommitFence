using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for fields.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class FieldWriterTests
{
    /// <summary>
    /// A plain field is private unless another access modifier is set, and ends in a semicolon.
    /// </summary>
    [Fact]
    public void AFieldIsPrivateByDefault()
    {
        var field = new FieldDeclaration { Name = "_count", ReturnType = TypeInfo.Int };

        CSharpFile.Start(4);
        CSharpFile.Field(field);

        Assert.Equal(ExpectedText.Lines("private int _count;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A readonly field writes readonly after the access modifier.
    /// </summary>
    [Fact]
    public void AReadonlyFieldWritesReadonlyAfterTheAccessModifier()
    {
        var field = new FieldDeclaration
        {
            Name = "_title",
            AccessModifier = AccessModifiers.Protected,
            IsReadonly = true,
            ReturnType = TypeInfo.String
        };

        CSharpFile.Start(4);
        CSharpFile.Field(field);

        Assert.Equal(ExpectedText.Lines("protected readonly string _title;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A static field writes static after the access modifier.
    /// </summary>
    [Fact]
    public void AStaticFieldWritesStaticAfterTheAccessModifier()
    {
        var field = new FieldDeclaration
        {
            Name = "Ready",
            AccessModifier = AccessModifiers.Internal,
            IsStatic = true,
            ReturnType = TypeInfo.Bool
        };

        CSharpFile.Start(4);
        CSharpFile.Field(field);

        Assert.Equal(ExpectedText.Lines("internal static bool Ready;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A field with a default value writes it after an equals sign; a blank default writes nothing.
    /// </summary>
    [Fact]
    public void AFieldWithADefaultValueWritesItAfterAnEqualsSign()
    {
        CSharpFile.Start(4);
        CSharpFile.Field(new FieldDeclaration { Name = "_limit", ReturnType = TypeInfo.Long, DefaultValue = "4000L" });
        CSharpFile.Field(new FieldDeclaration { Name = "_blank", ReturnType = TypeInfo.Short, DefaultValue = "  " });

        var expected = ExpectedText.Lines("private long _limit = 4000L;", "private short _blank;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The modifiers come in the order access, static, new, readonly, and the default value ends the line.
    /// </summary>
    [Fact]
    public void TheModifiersOfAFieldComeInTheirOrder()
    {
        var field = new FieldDeclaration
        {
            Name = "Empty",
            AccessModifier = AccessModifiers.Public,
            IsStatic = true,
            IsReadonly = true,
            InheritanceModifier = InheritanceModifiers.New,
            ReturnType = TypeInfo.Guid,
            DefaultValue = "Guid.Empty"
        };

        CSharpFile.Start(4);
        CSharpFile.Field(field);

        Assert.Equal(ExpectedText.Lines("public static new readonly Guid Empty = Guid.Empty;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A field with a summary is preceded by an empty line and the summary.
    /// </summary>
    [Fact]
    public void AFieldWithASummaryIsPrecededByItsComment()
    {
        var field = new FieldDeclaration
        {
            Name = "_depth",
            ReturnType = TypeInfo.Byte,
            Summary = new List<string> { "How deep the tree goes.", "Zero for the root." }
        };

        CSharpFile.Start(4);
        CSharpFile.Field(field);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>How deep the tree goes.</para>",
            "/// <para>Zero for the root.</para>",
            "/// </summary>",
            "private byte _depth;");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}