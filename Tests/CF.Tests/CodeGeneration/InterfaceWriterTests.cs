using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for the opening of an interface.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class InterfaceWriterTests
{
    /// <summary>
    /// An interface is public and opens a block.
    /// </summary>
    [Fact]
    public void AnInterfaceIsPublicAndOpensABlock()
    {
        var declaration = new InterfaceDeclaration { Name = "IShape" };

        CSharpFile.Start(4);
        CSharpFile.OpenInterface(declaration);

        Assert.Equal(ExpectedText.Lines("public interface IShape", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// An interface cannot be written with another access modifier: the access modifier set through the base interface is
    /// not the one the writer reads. This is how the writer is today and is pinned as it is.
    /// </summary>
    [Fact]
    public void AnInterfaceIsAlwaysWrittenPublic()
    {
        var declaration = new InterfaceDeclaration { Name = "IHidden" };
        var asDeclaration = (IDeclaration)declaration;

        asDeclaration.AccessModifier = AccessModifiers.Internal;

        CSharpFile.Start(4);
        CSharpFile.OpenInterface(declaration);

        Assert.Equal(AccessModifiers.Internal, asDeclaration.AccessModifier);
        Assert.Equal(ExpectedText.Lines("public interface IHidden", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// A partial interface writes partial before the keyword.
    /// </summary>
    [Fact]
    public void APartialInterfaceWritesPartialBeforeTheKeyword()
    {
        var declaration = new InterfaceDeclaration { Name = "IPart", IsPartial = true };

        CSharpFile.Start(4);
        CSharpFile.OpenInterface(declaration);

        Assert.Equal(ExpectedText.Lines("public partial interface IPart", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// The interfaces an interface extends follow a colon; a generic one writes its type parameters and constraints.
    /// </summary>
    [Fact]
    public void AnInterfaceWritesWhatItExtendsAndItsConstraints()
    {
        var declaration = new InterfaceDeclaration
        {
            Name = "IStore",
            Interfaces = new List<string> { "IReadable<TItem>", "IWritable" },
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TItem", Constraint = "class" },
                new GenericParameter { Name = "TKey" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenInterface(declaration);

        var expected = ExpectedText.Lines("public interface IStore<TItem, TKey> : IReadable<TItem>, IWritable where TItem : class", "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The attributes of an interface declaration are not written. This is how the writer is today and is pinned as it is.
    /// </summary>
    [Fact]
    public void TheAttributesOfAnInterfaceAreNotWritten()
    {
        var declaration = new InterfaceDeclaration { Name = "ILogged", Attributes = new List<string> { "Obsolete" } };

        CSharpFile.Start(4);
        CSharpFile.OpenInterface(declaration);

        Assert.Equal(ExpectedText.Lines("public interface ILogged", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// An interface with a namespace and a summary: the namespace first, then the summary, and the interface closed with a
    /// brace and nothing for the namespace.
    /// </summary>
    [Fact]
    public void AnInterfaceWithANamespaceWritesTheFileScopedNamespaceFirst()
    {
        var declaration = new InterfaceDeclaration
        {
            Name = "IClock",
            Namespace = "Time.Keeping",
            Summary = new List<string> { "Tells the time." }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenInterfaceWithNamespace(declaration);
        CSharpFile.CloseInterfaceWithNamespace();

        var expected = ExpectedText.Lines(
            "namespace Time.Keeping;",
            "",
            "/// <summary>",
            "/// <para>Tells the time.</para>",
            "/// </summary>",
            "public interface IClock",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Closing an interface writes one brace.
    /// </summary>
    [Fact]
    public void ClosingAnInterfaceWritesOneBrace()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenInterface(new InterfaceDeclaration { Name = "IGate" });
        CSharpFile.CloseInterface();

        Assert.Equal(ExpectedText.Lines("public interface IGate", "{", "}"), CSharpFile.ToString());
    }
}