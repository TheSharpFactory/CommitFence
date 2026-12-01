using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for enums and their members.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class EnumWriterTests
{
    /// <summary>
    /// An enum writes its access modifier and its name, and no underlying type when it has none.
    /// </summary>
    [Fact]
    public void AnEnumWritesItsAccessModifierAndItsName()
    {
        var declaration = new EnumDeclaration { Name = "Color", AccessModifier = AccessModifiers.Internal };

        CSharpFile.Start(4);
        CSharpFile.OpenEnum(declaration);

        Assert.Equal(ExpectedText.Lines("internal enum Color", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// An enum with a base type writes it after a colon.
    /// </summary>
    [Fact]
    public void AnEnumWithABaseTypeWritesItAfterAColon()
    {
        var declaration = new EnumDeclaration { Name = "Level", BaseType = TypeInfo.Byte };

        CSharpFile.Start(4);
        CSharpFile.OpenEnum(declaration);

        Assert.Equal(ExpectedText.Lines("public enum Level : byte", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// Members are written with a comma after each; one with a value writes it after an equals sign, and a blank value
    /// writes none.
    /// </summary>
    [Fact]
    public void MembersAreWrittenWithACommaAndAnOptionalValue()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenEnum(new EnumDeclaration { Name = "Suit" });
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Hearts" });
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Spades", Value = "7" });
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Clubs", Value = "  " });
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Mask", Value = "Hearts | Spades" });
        CSharpFile.CloseEnum();

        var expected = ExpectedText.Lines(
            "public enum Suit",
            "{",
            "    Hearts,",
            "    Spades = 7,",
            "    Clubs,",
            "    Mask = Hearts | Spades,",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The summary of an enum and of a member are written above them, the member's one level deeper.
    /// </summary>
    [Fact]
    public void TheSummariesOfAnEnumAndOfAMemberAreWrittenAboveThem()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenEnum(new EnumDeclaration { Name = "Mode", Summary = new List<string> { "How it runs." } });
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Fast", Summary = new List<string> { "No checks." } });

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>How it runs.</para>",
            "/// </summary>",
            "public enum Mode",
            "{",
            "",
            "    /// <summary>",
            "    /// <para>No checks.</para>",
            "    /// </summary>",
            "    Fast,");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An enum with a namespace writes the file-scoped namespace first and closes with one brace.
    /// </summary>
    [Fact]
    public void AnEnumWithANamespaceWritesTheFileScopedNamespaceFirst()
    {
        var declaration = new EnumDeclaration
        {
            Name = "Kind",
            Namespace = "Zoo.Animals",
            AccessModifier = AccessModifiers.Public,
            BaseType = TypeInfo.Long
        };

        CSharpFile.Start(4);
        CSharpFile.OpenEnumWithNamespace(declaration);
        CSharpFile.EnumMember(new EnumMemberDeclaration { Name = "Cat" });
        CSharpFile.CloseEnumWithNamespace();

        var expected = ExpectedText.Lines(
            "namespace Zoo.Animals;",
            "public enum Kind : long",
            "{",
            "    Cat,",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}