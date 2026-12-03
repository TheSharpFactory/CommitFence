using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for the start of a method (modifiers, return type and name), one branch per test.
/// The signature is written by one private routine that methods, properties and fields share; it is reached here through
/// DeclareMethod.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class MethodSignatureTests
{
    /// <summary>
    /// An access modifier, then static, then the return type and the name.
    /// </summary>
    [Fact]
    public void AnAccessModifierAndStaticComeBeforeTheReturnTypeAndTheName()
    {
        var method = new MethodDeclaration
        {
            Name = "BuildReport",
            AccessModifier = AccessModifiers.Internal,
            IsStatic = true,
            ReturnType = TypeInfo.Int
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("internal static int BuildReport()"), CSharpFile.ToString());
    }

    /// <summary>
    /// Every access modifier writes its own keyword, one method each.
    /// </summary>
    [Fact]
    public void EveryAccessModifierWritesItsKeyword()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "OpenDoor", AccessModifier = AccessModifiers.Public });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "LockSafe", AccessModifier = AccessModifiers.Private });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "CheckPulse", AccessModifier = AccessModifiers.Protected });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "ReadMeter", AccessModifier = AccessModifiers.Internal });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "FillTank", AccessModifier = AccessModifiers.ProtectedInternal });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "DrainPipe", AccessModifier = AccessModifiers.PrivateProtected });

        var expected = ExpectedText.Lines(
            "public void OpenDoor()",
            "private void LockSafe()",
            "protected void CheckPulse()",
            "internal void ReadMeter()",
            "protected internal void FillTank()",
            "private protected void DrainPipe()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The new modifier is written after static and replaces the inheritance modifier.
    /// </summary>
    [Fact]
    public void NewHidesAMemberAndComesAfterStatic()
    {
        var method = new MethodDeclaration
        {
            Name = "ShadowValue",
            AccessModifier = AccessModifiers.Protected,
            IsStatic = true,
            InheritanceModifier = InheritanceModifiers.New,
            ReturnType = TypeInfo.Bool
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("protected static new bool ShadowValue()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An abstract method is written with abstract before the return type and ends in a semicolon.
    /// </summary>
    [Fact]
    public void AbstractIsWrittenBeforeTheReturnType()
    {
        var method = new MethodDeclaration
        {
            Name = "DrawShape",
            AccessModifier = AccessModifiers.Protected,
            InheritanceModifier = InheritanceModifiers.Abstract,
            ReturnType = TypeInfo.String
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("protected abstract string DrawShape();"), CSharpFile.ToString());
    }

    /// <summary>
    /// A sealed method is written with sealed before the return type.
    /// </summary>
    [Fact]
    public void SealedIsWrittenBeforeTheReturnType()
    {
        var method = new MethodDeclaration
        {
            Name = "FreezeState",
            AccessModifier = AccessModifiers.Public,
            InheritanceModifier = InheritanceModifiers.Sealed,
            ReturnType = TypeInfo.Long
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("public sealed long FreezeState()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An override method is written with override before the return type.
    /// </summary>
    [Fact]
    public void OverrideIsWrittenBeforeTheReturnType()
    {
        var method = new MethodDeclaration
        {
            Name = "RenderText",
            AccessModifier = AccessModifiers.Internal,
            InheritanceModifier = InheritanceModifiers.Override,
            ReturnType = TypeInfo.Object
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("internal override object RenderText()"), CSharpFile.ToString());
    }

    /// <summary>
    /// A virtual method is written with virtual before the return type.
    /// </summary>
    [Fact]
    public void VirtualIsWrittenBeforeTheReturnType()
    {
        var method = new MethodDeclaration
        {
            Name = "WeighCargo",
            AccessModifier = AccessModifiers.Private,
            InheritanceModifier = InheritanceModifiers.Virtual,
            ReturnType = TypeInfo.Decimal
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("private virtual decimal WeighCargo()"), CSharpFile.ToString());
    }

    /// <summary>
    /// With no access modifier (an explicit interface implementation) nothing is written before the return type.
    /// </summary>
    [Fact]
    public void NoAccessModifierWritesNothingBeforeTheReturnType()
    {
        var method = new MethodDeclaration
        {
            Name = "IWorker.Execute",
            AccessModifier = AccessModifiers.None,
            ReturnType = TypeInfo.Guid
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("Guid IWorker.Execute()"), CSharpFile.ToString());
    }

    /// <summary>
    /// A partial method is written as the word partial alone: its access modifier, static and inheritance modifier are
    /// left out, and it ends in a semicolon.
    /// </summary>
    [Fact]
    public void APartialMethodWritesOnlyPartial()
    {
        var method = new MethodDeclaration
        {
            Name = "OnLoaded",
            AccessModifier = AccessModifiers.Public,
            IsStatic = true,
            IsPartial = true,
            InheritanceModifier = InheritanceModifiers.Override,
            ReturnType = TypeInfo.Void,
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "source", ParamType = "string" } }
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("partial void OnLoaded(string source);"), CSharpFile.ToString());
    }

    /// <summary>
    /// A member of an interface has no modifier at all, whatever else is set, and ends in a semicolon.
    /// </summary>
    [Fact]
    public void AnInterfaceMemberWritesNoModifiers()
    {
        var method = new MethodDeclaration
        {
            Name = "Describe",
            AccessModifier = AccessModifiers.Private,
            IsStatic = true,
            IsInterfaceMember = true,
            InheritanceModifier = InheritanceModifiers.Virtual,
            ReturnType = TypeInfo.Short
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("short Describe();"), CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that returns nothing keeps void after async.
    /// </summary>
    [Fact]
    public void AnAsyncVoidMethodIsWrittenWithAsyncAndVoid()
    {
        var method = new MethodDeclaration
        {
            Name = "FireEvent",
            AccessModifier = AccessModifiers.Private,
            IsAsync = true,
            ReturnType = TypeInfo.Void
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("private async void FireEvent()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that returns Task is not wrapped again.
    /// </summary>
    [Fact]
    public void AnAsyncTaskMethodIsNotWrappedInTaskAgain()
    {
        var method = new MethodDeclaration
        {
            Name = "RunJob",
            AccessModifier = AccessModifiers.Public,
            IsAsync = true,
            ReturnType = TypeInfo.Task
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("public async Task RunJob()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that returns another type wraps it: Task of that type, with the list form of a type inside.
    /// </summary>
    [Fact]
    public void AnAsyncMethodThatReturnsAnotherTypeWrapsItInTask()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration
        {
            Name = "LoadName",
            AccessModifier = AccessModifiers.Public,
            IsAsync = true,
            ReturnType = TypeInfo.String
        });
        CSharpFile.DeclareMethod(new MethodDeclaration
        {
            Name = "ListParts",
            AccessModifier = AccessModifiers.Internal,
            IsAsync = true,
            ReturnType = new TypeInfo("Part", false, false, true)
        });

        var expected = ExpectedText.Lines(
            "public async Task<string> LoadName()",
            "internal async Task<List<Part>> ListParts()");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that skips the await is declared without the async keyword but keeps the Task wrapping.
    /// </summary>
    [Fact]
    public void SkipAwaitDropsTheAsyncKeywordAndKeepsTheTaskWrapping()
    {
        var method = new MethodDeclaration
        {
            Name = "ForwardCall",
            AccessModifier = AccessModifiers.Protected,
            IsAsync = true,
            SkipAwait = true,
            ReturnType = TypeInfo.Double
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("protected Task<double> ForwardCall()"), CSharpFile.ToString());
    }

    /// <summary>
    /// An async member of an interface has no async keyword but its return type is wrapped in Task.
    /// </summary>
    [Fact]
    public void AnAsyncInterfaceMemberHasNoAsyncKeyword()
    {
        var method = new MethodDeclaration
        {
            Name = "CountRows",
            IsAsync = true,
            IsInterfaceMember = true,
            ReturnType = TypeInfo.Int
        };

        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(method);

        Assert.Equal(ExpectedText.Lines("Task<int> CountRows();"), CSharpFile.ToString());
    }

    /// <summary>
    /// The text of a type: nullable, array and list forms of a name.
    /// </summary>
    [Fact]
    public void TheReturnTypeIsWrittenWithItsNullableArrayAndListForms()
    {
        CSharpFile.Start(4);
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "FindAge", ReturnType = TypeInfo.IntNullable });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "GetBytes", ReturnType = TypeInfo.ByteArray });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "ListNames", ReturnType = TypeInfo.StringList });
        CSharpFile.DeclareMethod(new MethodDeclaration { Name = "ListWidgets", ReturnType = new TypeInfo("Widget", true, true, true) });

        var expected = ExpectedText.Lines(
            "public int? FindAge()",
            "public byte[] GetBytes()",
            "public List<string> ListNames()",
            "public List<Widget?[]> ListWidgets()");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}