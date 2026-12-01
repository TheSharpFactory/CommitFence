using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for constructors: instance, static and empty.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class ConstructorWriterTests
{
    /// <summary>
    /// An instance constructor writes its access modifier, its parameters without their default values and its base call.
    /// </summary>
    [Fact]
    public void AnInstanceConstructorWritesItsParametersAndItsBaseCall()
    {
        var constructor = new ConstructorDeclaration
        {
            Name = "Invoice",
            AccessModifier = AccessModifiers.Internal,
            BaseConstructor = "base(number, owner)",
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "number", ParamType = "string", DefaultValue = "\"A-1\"" },
                new MethodParameter { Name = "owner", ParamType = "int" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.Constructor(constructor);

        Assert.Equal(ExpectedText.Lines("internal Invoice(string number, int owner) : base(number, owner)"), CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor with no parameters and no base call writes empty parentheses and nothing after them.
    /// </summary>
    [Fact]
    public void AConstructorWithoutParametersOrBaseCallWritesOnlyItsName()
    {
        CSharpFile.Start(4);
        CSharpFile.Constructor(new ConstructorDeclaration { Name = "Ledger", AccessModifier = AccessModifiers.Protected });
        CSharpFile.Constructor(new ConstructorDeclaration
        {
            Name = "Vault",
            AccessModifier = AccessModifiers.Private,
            BaseConstructor = "  ",
            Parameters = new List<MethodParameter>()
        });

        var expected = ExpectedText.Lines("protected Ledger()", "private Vault()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A static constructor writes static in place of its access modifier.
    /// </summary>
    [Fact]
    public void AStaticConstructorWritesStaticInPlaceOfTheAccessModifier()
    {
        var constructor = new ConstructorDeclaration
        {
            Name = "Registry",
            AccessModifier = AccessModifiers.Private,
            IsStatic = true
        };

        CSharpFile.Start(4);
        CSharpFile.Constructor(constructor);

        Assert.Equal(ExpectedText.Lines("static Registry()"), CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor with no access modifier writes a space before its name. This is how the writer is today; the space is a
    /// defect of the writer and is pinned as it is.
    /// </summary>
    [Fact]
    public void AConstructorWithNoAccessModifierStartsWithASpace()
    {
        var constructor = new ConstructorDeclaration { Name = "Orphan", AccessModifier = AccessModifiers.None };

        CSharpFile.Start(4);
        CSharpFile.Constructor(constructor);

        Assert.Equal(ExpectedText.Lines(" Orphan()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An empty constructor is the declaration followed by an empty block.
    /// </summary>
    [Fact]
    public void AnEmptyConstructorIsTheDeclarationAndAnEmptyBlock()
    {
        var constructor = new ConstructorDeclaration
        {
            Name = "Gateway",
            AccessModifier = AccessModifiers.Public,
            BaseConstructor = "base(port)",
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "port", ParamType = "int" } }
        };

        CSharpFile.Start(4);
        CSharpFile.ConstructorEmpty(constructor);

        var expected = ExpectedText.Lines("public Gateway(int port) : base(port)", "{", "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An empty static constructor is the static declaration followed by an empty block.
    /// </summary>
    [Fact]
    public void AnEmptyStaticConstructorIsTheStaticDeclarationAndAnEmptyBlock()
    {
        var constructor = new ConstructorDeclaration { Name = "Clock", IsStatic = true };

        CSharpFile.Start(4);
        CSharpFile.ConstructorEmpty(constructor);

        Assert.Equal(ExpectedText.Lines("static Clock()", "{", "}"), CSharpFile.ToString());
    }
}