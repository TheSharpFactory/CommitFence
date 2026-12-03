using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text DeclareMethod writes after the signature: generic parameters and their constraints, the parameters, the
/// attributes and the semicolon of a method without a body.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclareMethodTests
{
    /// <summary>
    /// Generic parameters without constraints are written between angle brackets and nothing follows the parentheses.
    /// </summary>
    [Fact]
    public void GenericParametersWithoutConstraintsAreWrittenInAngleBrackets()
    {
        var method = new MethodDeclaration
        {
            Name = "Lookup",
            ReturnType = new TypeInfo("TValue"),
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TKey" },
                new GenericParameter { Name = "TValue" }
            },
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "key", ParamType = "TKey" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("public TValue Lookup<TKey, TValue>(TKey key)"), CSharpFile.ToString());
    }

    /// <summary>
    /// Each generic parameter that has a constraint gets a where clause after the parentheses, in the order of the
    /// parameters; one without a constraint (or with a blank one) gets none.
    /// </summary>
    [Fact]
    public void GenericConstraintsAreWrittenAfterTheParametersInOrder()
    {
        var method = new MethodDeclaration
        {
            Name = "Bind",
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TModel", Constraint = "class" },
                new GenericParameter { Name = "TKey" },
                new GenericParameter { Name = "TView", Constraint = "  " },
                new GenericParameter { Name = "TItem", Constraint = "new()" }
            },
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "model", ParamType = "TModel" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        var expected = ExpectedText.Lines("public void Bind<TModel, TKey, TView, TItem>(TModel model) where TModel : class where TItem : new()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method with no list of generic parameters, and one with an empty list, are not generic.
    /// </summary>
    [Fact]
    public void ANullOrEmptyListOfGenericParametersWritesNoAngleBrackets()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "NoGenerics" });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "EmptyGenerics", GenericParams = new GenericParameterList() });

        var expected = ExpectedText.Lines("public void NoGenerics()", "public void EmptyGenerics()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Parameters are written as type, name and, when they have one, a default value; a null, empty or blank default
    /// writes nothing.
    /// </summary>
    [Fact]
    public void ParametersAreWrittenWithTheirDefaultValues()
    {
        var method = new MethodDeclaration
        {
            Name = "Connect",
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "host", ParamType = "string" },
                new MethodParameter { Name = "retries", ParamType = "int", DefaultValue = "3" },
                new MethodParameter { Name = "label", ParamType = "string", DefaultValue = "" },
                new MethodParameter { Name = "strict", ParamType = "bool", DefaultValue = "  " },
                new MethodParameter { Name = "timeout", ParamType = "TimeSpan", DefaultValue = "TimeSpan.Zero" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        var expected = ExpectedText.Lines("public void Connect(string host, int retries = 3, string label, bool strict, TimeSpan timeout = TimeSpan.Zero)");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A null list of parameters and an empty one both write empty parentheses.
    /// </summary>
    [Fact]
    public void ANullOrEmptyListOfParametersWritesEmptyParentheses()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "WithNull", Parameters = null });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "WithEmpty", Parameters = new List<MethodParameter>() });

        var expected = ExpectedText.Lines("public void WithNull()", "public void WithEmpty()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Each attribute is written on its own line above the signature, in brackets.
    /// </summary>
    [Fact]
    public void AttributesAreWrittenOnTheirOwnLinesAboveTheMethod()
    {
        var method = new MethodDeclaration
        {
            Name = "Retire",
            Attributes = new List<string> { "Obsolete(\"use Replace\")", "MethodImpl(MethodImplOptions.NoInlining)" }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        var expected = ExpectedText.Lines(
            "[Obsolete(\"use Replace\")]",
            "[MethodImpl(MethodImplOptions.NoInlining)]",
            "public void Retire()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A null list of attributes and an empty one write no attribute line.
    /// </summary>
    [Fact]
    public void ANullOrEmptyListOfAttributesWritesNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "NoAttributes", Attributes = null });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "EmptyAttributes", Attributes = new List<string>() });

        var expected = ExpectedText.Lines("public void NoAttributes()", "public void EmptyAttributes()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An abstract method ends in a semicolon after its constraints.
    /// </summary>
    [Fact]
    public void AnAbstractMethodEndsInASemicolonAfterItsConstraints()
    {
        var method = new MethodDeclaration
        {
            Name = "Convert",
            InheritanceModifier = InheritanceModifiers.Abstract,
            ReturnType = new TypeInfo("TOut"),
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TIn" },
                new GenericParameter { Name = "TOut", Constraint = "class" }
            },
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "input", ParamType = "TIn" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("public abstract TOut Convert<TIn, TOut>(TIn input) where TOut : class;"), CSharpFile.ToString());
    }

    /// <summary>
    /// A partial method ends in a semicolon after its constraints.
    /// </summary>
    [Fact]
    public void APartialMethodEndsInASemicolonAfterItsConstraints()
    {
        var method = new MethodDeclaration
        {
            Name = "Hook",
            IsPartial = true,
            GenericParams = new GenericParameterList { new GenericParameter { Name = "TValue", Constraint = "struct" } },
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "value", ParamType = "TValue" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("partial void Hook<TValue>(TValue value) where TValue : struct;"), CSharpFile.ToString());
    }

    /// <summary>
    /// An interface method ends in a semicolon after its constraints.
    /// </summary>
    [Fact]
    public void AnInterfaceMethodEndsInASemicolonAfterItsConstraints()
    {
        var method = new MethodDeclaration
        {
            Name = "Measure",
            IsInterfaceMember = true,
            ReturnType = TypeInfo.Int,
            GenericParams = new GenericParameterList { new GenericParameter { Name = "TShape", Constraint = "IShape" } },
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "item", ParamType = "TShape" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("int Measure<TShape>(TShape item) where TShape : IShape;"), CSharpFile.ToString());
    }

    /// <summary>
    /// An ordinary method writes neither a semicolon nor a body: the caller opens the block.
    /// </summary>
    [Fact]
    public void AnOrdinaryMethodWritesNoSemicolonAndNoBody()
    {
        var method = new MethodDeclaration { Name = "Spin", ReturnType = TypeInfo.Float };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);
        CSharpFile.OpenBlock();
        CSharpFile.Return("1f");
        CSharpFile.CloseBlock();

        var expected = ExpectedText.Lines("public float Spin()", "{", "    return 1f;", "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}