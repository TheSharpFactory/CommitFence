using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the declarations of the generator give for themselves: the type names, the type parameters and the calls
/// the writers and the generators build from them.
/// </summary>
public sealed class DeclarationModelTests
{
    /// <summary>
    /// A type name is written with its nullable mark, then its array brackets, then wrapped in List when it is a list.
    /// </summary>
    [Fact]
    public void ATypeNameIsWrittenWithItsNullableArrayAndListForms()
    {
        Assert.Equal("Item", new TypeInfo("Item").ToString());
        Assert.Equal("Vector?", new TypeInfo("Vector", true).ToString());
        Assert.Equal("Cell[]", new TypeInfo("Cell", false, true).ToString());
        Assert.Equal("List<Row>", new TypeInfo("Row", false, false, true).ToString());
        Assert.Equal("List<Pixel?[]>", new TypeInfo("Pixel", true, true, true).ToString());
        Assert.Equal("List<DateTimeOffset?>", TypeInfo.DateTimeOffsetNullableList.ToString());
        Assert.Equal("Microsoft.SqlServer.Types.SqlGeometry[]", TypeInfo.SqlGeometryArray.ToString());
    }

    /// <summary>
    /// Only the type named void is void and only the type named Task is a task; a type made from a generic parameter is
    /// neither, whatever its name.
    /// </summary>
    [Fact]
    public void OnlyTheNamesVoidAndTaskMakeAVoidOrATaskType()
    {
        Assert.True(TypeInfo.Void.IsVoid);
        Assert.False(TypeInfo.Void.IsTask);
        Assert.True(TypeInfo.Task.IsTask);
        Assert.False(TypeInfo.Task.IsVoid);
        Assert.False(new TypeInfo("task").IsTask);
        Assert.False(new TypeInfo(new GenericParameter { Name = "Task" }).IsTask);
        Assert.Equal("Task", new TypeInfo(new GenericParameter { Name = "Task" }).ToString());
    }

    /// <summary>
    /// The names of the generic parameters are written separated by a comma and a space, and an empty list writes nothing.
    /// </summary>
    [Fact]
    public void AListOfGenericParametersWritesItsNames()
    {
        var parameters = new GenericParameterList
        {
            new GenericParameter { Name = "TFirst", Constraint = "class" },
            new GenericParameter { Name = "TSecond" }
        };

        Assert.Equal("TFirst, TSecond", parameters.ToString());
        Assert.Equal(string.Empty, new GenericParameterList().ToString());
        Assert.Equal("TOnly", new GenericParameterList(new List<GenericParameter> { new GenericParameter { Name = "TOnly" } }).ToString());
        Assert.Equal("TThird", new GenericParameter { Name = "TThird", Constraint = "struct" }.ToString());
    }

    /// <summary>
    /// The type of a class is its name, with its type parameters when it is generic; the first answer is kept.
    /// </summary>
    [Fact]
    public void TheTypeOfAClassIsItsNameWithItsTypeParameters()
    {
        var plain = new ClassDeclaration { Name = "Plain" };
        var generic = new ClassDeclaration
        {
            Name = "Pair",
            GenericParams = new GenericParameterList { new GenericParameter { Name = "TLeft" }, new GenericParameter { Name = "TRight" } }
        };

        Assert.Equal("Plain", plain.ReturnType.ToString());
        Assert.Equal("Pair<TLeft, TRight>", generic.ReturnType.ToString());
        Assert.False(plain.IsGeneric);
        Assert.True(generic.IsGeneric);

        generic.Name = "Renamed";

        Assert.Equal("Pair<TLeft, TRight>", generic.ReturnType.ToString());
    }

    /// <summary>
    /// A class is derived when its base class has text, and implements interfaces when the list has one.
    /// </summary>
    [Fact]
    public void AClassKnowsWhetherItIsDerivedAndWhetherItImplementsInterfaces()
    {
        var derived = new ClassDeclaration { BaseClass = "Base", Interfaces = new List<string> { "IOne" } };
        var blank = new ClassDeclaration { BaseClass = "  ", Interfaces = new List<string>() };

        Assert.True(derived.IsDerived);
        Assert.True(derived.ImplementsInterfaces);
        Assert.False(blank.IsDerived);
        Assert.False(blank.ImplementsInterfaces);
        Assert.False(new ClassDeclaration().ImplementsInterfaces);
    }

    /// <summary>
    /// The call to a method is its name and its parameter names; an async method is awaited unless the call skips the await.
    /// </summary>
    [Fact]
    public void TheCallToAMethodIsItsNameAndItsParameterNames()
    {
        var method = new MethodDeclaration
        {
            Name = "Fetch",
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "url", ParamType = "string" },
                new MethodParameter { Name = "tries", ParamType = "int" },
                new MethodParameter { Name = "token", ParamType = "CancellationToken" }
            }
        };
        var asynchronous = new MethodDeclaration { Name = "Store", IsAsync = true };

        Assert.Equal("Fetch(url, tries, token)", method.GenerateCall());
        Assert.Equal("Store()", new MethodDeclaration { Name = "Store" }.GenerateCall());
        Assert.Equal("await Store()", asynchronous.GenerateCall());
        Assert.Equal("Store()", asynchronous.GenerateCall(true));
        Assert.Equal("await Store()", asynchronous.GenerateCall(false));
        Assert.Equal("Solo(only)", new MethodDeclaration
        {
            Name = "Solo",
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "only", ParamType = "int" } }
        }.GenerateCall());
    }

    /// <summary>
    /// The call to a constructor is new, its name and its parameter names.
    /// </summary>
    [Fact]
    public void TheCallToAConstructorIsNewItsNameAndItsParameterNames()
    {
        var constructor = new ConstructorDeclaration
        {
            Name = "Segment",
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "start", ParamType = "int" },
                new MethodParameter { Name = "end", ParamType = "int" }
            }
        };

        Assert.Equal("new Segment(start, end)", constructor.GenerateCall());
        Assert.Equal("new Empty()", new ConstructorDeclaration { Name = "Empty" }.GenerateCall());
    }

    /// <summary>
    /// The defaults of the declarations: a field is private, everything else is public, and a property is an auto property.
    /// </summary>
    [Fact]
    public void TheDefaultsOfTheDeclarationsAreTheOnesTheWritersRelyOn()
    {
        Assert.Equal(AccessModifiers.Private, new FieldDeclaration().AccessModifier);
        Assert.Equal(AccessModifiers.Public, new MethodDeclaration().AccessModifier);
        Assert.Equal(AccessModifiers.None, new FieldDeclaration().SetterModifier);
        Assert.Equal(PropertyKind.Auto, new PropertyDeclaration().Kind);
        Assert.Equal(AccessModifiers.None, new PropertyDeclaration().SetterModifier);
        Assert.Equal(InheritanceModifiers.None, new MethodDeclaration().InheritanceModifier);
        Assert.Equal(string.Empty, new MethodParameter().Description);
        Assert.Equal(ArtifactKind.Constructor, new ConstructorDeclaration().Artifact);
        Assert.Equal(ArtifactKind.EnumMember, new EnumMemberDeclaration().Artifact);
    }
}