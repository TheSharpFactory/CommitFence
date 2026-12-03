using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for namespaces (Namespaces.cs) and using directives (UsingDirectives.cs).
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class NamespaceAndUsingTextTests
{
    /// <summary>
    /// A file-scoped namespace is written at the left margin, whatever the indentation, and nothing closes it.
    /// </summary>
    [Fact]
    public void AFileScopedNamespaceIsWrittenAtTheLeftMargin()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.OpenNamespace("Shop.Orders");

        Assert.Equal(ExpectedText.Lines("namespace Shop.Orders;"), CSharpFile.ToString());
    }

    /// <summary>
    /// Namespaces with a body can be nested, indent what follows and are closed from the innermost out.
    /// </summary>
    [Fact]
    public void NamespacesWithABodyAreNestedAndClosedFromTheInnermostOut()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenNamespaceBlock("Outer.Space");
        CSharpFile.OpenNamespaceBlock("Inner.Space");
        CSharpFile.Line("body()");
        CSharpFile.CloseNamespaceBlock();
        CSharpFile.CloseNamespaceBlock();

        var expected = ExpectedText.Lines(
            "namespace Outer.Space",
            "{",
            "    namespace Inner.Space",
            "    {",
            "        body();",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Closing a namespace block when none is open still writes a brace at the left margin.
    /// </summary>
    [Fact]
    public void ClosingANamespaceBlockWhenNoneIsOpenStillWritesABrace()
    {
        CSharpFile.Start(4);
        CSharpFile.CloseNamespaceBlock();
        CSharpFile.Line("after()");

        Assert.Equal(ExpectedText.Lines("}", "after();"), CSharpFile.ToString());
    }

    /// <summary>
    /// Closing the last type of a namespace with a body closes the type and then the namespace.
    /// </summary>
    [Fact]
    public void ClosingTheLastTypeClosesTheNamespaceBlockToo()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenNamespaceBlock("Block.Space");
        CSharpFile.OpenClass("public", "Widget");
        CSharpFile.CloseTypeWithNamespace();

        var expected = ExpectedText.Lines(
            "namespace Block.Space",
            "{",
            "    public class Widget",
            "    {",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// With a file-scoped namespace, closing the last type closes only the type.
    /// </summary>
    [Fact]
    public void ClosingTheLastTypeWithAFileScopedNamespaceClosesOnlyTheType()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenNamespace("Scoped.Space");
        CSharpFile.OpenClass("public", "Gadget");
        CSharpFile.CloseTypeWithNamespace();

        var expected = ExpectedText.Lines("namespace Scoped.Space;", "public class Gadget", "{", "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Starting a new file forgets the namespace blocks the last one left open.
    /// </summary>
    [Fact]
    public void StartingANewFileForgetsTheNamespaceBlocksLeftOpen()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenNamespaceBlock("Left.Open");

        CSharpFile.Start(4);
        CSharpFile.OpenClass("public", "Fresh");
        CSharpFile.CloseTypeWithNamespace();

        Assert.Equal(ExpectedText.Lines("public class Fresh", "{", "}"), CSharpFile.ToString());
    }

    /// <summary>
    /// A using, a using static, an alias and a global using each write their keyword and end in a semicolon.
    /// </summary>
    [Fact]
    public void EveryKindOfUsingWritesItsKeywordAndASemicolon()
    {
        CSharpFile.Start(4);
        CSharpFile.UsingNamespace("System.Text");
        CSharpFile.UsingStatic("System.Math");
        CSharpFile.UsingAlias("Json", "System.Text.Json");
        CSharpFile.GlobalUsing("System.IO");

        var expected = ExpectedText.Lines(
            "using System.Text;",
            "using static System.Math;",
            "using Json = System.Text.Json;",
            "global using System.IO;");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A name that already ends in a semicolon gets no second one.
    /// </summary>
    [Fact]
    public void ANameThatAlreadyEndsInASemicolonGetsNoSecondOne()
    {
        CSharpFile.Start(4);
        CSharpFile.UsingNamespace("System.Net;");
        CSharpFile.UsingStatic("System.Console;");
        CSharpFile.UsingAlias("Http", "System.Net.Http;");
        CSharpFile.GlobalUsing("System.Linq;");

        var expected = ExpectedText.Lines(
            "using System.Net;",
            "using static System.Console;",
            "using Http = System.Net.Http;",
            "global using System.Linq;");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}