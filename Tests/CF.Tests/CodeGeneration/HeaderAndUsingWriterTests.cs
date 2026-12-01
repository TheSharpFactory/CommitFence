using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for the header of a generated file and for its using directives.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class HeaderAndUsingWriterTests
{
    private static string Banner { get; } = "/************************************************";

    private static string BannerEnd { get; } = "************************************************/";

    /// <summary>
    /// The header of a class that is not partial: the token, the banner naming the kind of the type, and an empty line.
    /// </summary>
    [Fact]
    public void TheHeaderOfAClassThatIsNotPartialIsTheTokenAndTheBanner()
    {
        var declaration = new ClassDeclaration { Name = "Wheel", Namespace = "Car.Parts" };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// <generated-by-tool>");

        var expected = ExpectedText.Lines(
            "// <generated-by-tool>",
            Banner,
            "This Class has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header of a partial class explains how to add code to it, with the declaration to write, generic parameters
    /// included.
    /// </summary>
    [Fact]
    public void TheHeaderOfAPartialClassShowsTheDeclarationToWrite()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Wheel",
            Namespace = "Car.Parts",
            AccessModifier = AccessModifiers.Internal,
            IsPartial = true,
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TTire" },
                new GenericParameter { Name = "TRim", Constraint = "class" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// <start-of-file>");

        var expected = ExpectedText.Lines(
            "// <start-of-file>",
            Banner,
            "This Class has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            "To add your own code create a partial Class in",
            "a separate file with the following declaration:",
            "",
            "namespace Car.Parts;",
            "internal partial class Wheel<TTire, TRim>",
            "{",
            "}",
            "",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header of a partial interface names the kind Interface and writes the interface keyword.
    /// </summary>
    [Fact]
    public void TheHeaderOfAPartialInterfaceNamesTheInterfaceKeyword()
    {
        var declaration = new InterfaceDeclaration { Name = "IGauge", Namespace = "Dash.Board", IsPartial = true };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// token");

        var expected = ExpectedText.Lines(
            "// token",
            Banner,
            "This Interface has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            "To add your own code create a partial Interface in",
            "a separate file with the following declaration:",
            "",
            "namespace Dash.Board;",
            "public partial interface IGauge",
            "{",
            "}",
            "",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header of a partial enum writes the enum keyword and no type parameters.
    /// </summary>
    [Fact]
    public void TheHeaderOfAPartialEnumWritesTheEnumKeyword()
    {
        var declaration = new EnumDeclaration
        {
            Name = "Gear",
            Namespace = "Drive.Train",
            AccessModifier = AccessModifiers.Protected,
            IsPartial = true
        };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// marker");

        var expected = ExpectedText.Lines(
            "// marker",
            Banner,
            "This Enum has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            "To add your own code create a partial Enum in",
            "a separate file with the following declaration:",
            "",
            "namespace Drive.Train;",
            "protected partial enum Gear",
            "{",
            "}",
            "",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header of a partial struct writes the struct keyword.
    /// </summary>
    [Fact]
    public void TheHeaderOfAPartialStructWritesTheStructKeyword()
    {
        var declaration = new StubDeclaration(ArtifactKind.Struct)
        {
            Name = "Point",
            Namespace = "Geo.Plane",
            AccessModifier = AccessModifiers.Public,
            IsPartial = true
        };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// top");

        var expected = ExpectedText.Lines(
            "// top",
            Banner,
            "This Struct has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            "To add your own code create a partial Struct in",
            "a separate file with the following declaration:",
            "",
            "namespace Geo.Plane;",
            "public partial struct Point",
            "{",
            "}",
            "",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header of a partial declaration of a kind with no keyword of its own writes the kind in lower case.
    /// </summary>
    [Fact]
    public void TheHeaderOfAPartialDeclarationOfAnotherKindWritesTheKindInLowerCase()
    {
        var declaration = new PropertyDeclaration
        {
            Name = "Odd",
            Namespace = "Strange.Place",
            AccessModifier = AccessModifiers.Private,
            IsPartial = true
        };

        CSharpFile.Start(4);
        CSharpFile.Header(declaration, "// odd");

        var expected = ExpectedText.Lines(
            "// odd",
            Banner,
            "This Property has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            "To add your own code create a partial Property in",
            "a separate file with the following declaration:",
            "",
            "namespace Strange.Place;",
            "private partial property Odd",
            "{",
            "}",
            "",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The header for a kind of artifact alone is the token and the banner.
    /// </summary>
    [Fact]
    public void TheHeaderForAKindOfArtifactIsTheTokenAndTheBanner()
    {
        CSharpFile.Start(4);
        CSharpFile.Header(ArtifactKind.Method, "// for a method");

        var expected = ExpectedText.Lines(
            "// for a method",
            Banner,
            "This Method has been generated dynamically.",
            "Any changes you make here will be overwritten.",
            BannerEnd,
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A null list of usings and an empty one write nothing, not even the empty line that ends a list.
    /// </summary>
    [Fact]
    public void ANullOrEmptyListOfUsingsWritesNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.UsingStatements(null);
        CSharpFile.UsingStatements(new List<UsingNamespace>());

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// A using is written once for each name and alias together; an alias that is required is written as an alias with its
    /// comment right after the semicolon, and the list ends with an empty line.
    /// </summary>
    [Fact]
    public void UsingsAreWrittenOnceAndAliasesWithTheirComments()
    {
        var usings = new List<UsingNamespace>
        {
            new UsingNamespace { Name = "System.Text" },
            new UsingNamespace { Name = "System.IO" },
            new UsingNamespace { Name = "System.Text" },
            new UsingNamespace { Name = "Newtonsoft.Json.Linq", Alias = "JL", AliasRequired = true, AliasComment = " // short name" },
            new UsingNamespace { Name = "Newtonsoft.Json.Linq", Alias = "JL", AliasRequired = true, AliasComment = " // again" },
            new UsingNamespace { Name = "Other.Library", Alias = "OL", AliasRequired = true }
        };

        CSharpFile.Start(4);
        CSharpFile.UsingStatements(usings);

        var expected = ExpectedText.Lines(
            "using System.Text;",
            "using System.IO;",
            "using JL = Newtonsoft.Json.Linq; // short name",
            "using OL = Other.Library;",
            "");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The same name with a different alias is written again as a plain using, so the line is repeated when the alias is not
    /// required. This is how the writer is today and is pinned as it is.
    /// </summary>
    [Fact]
    public void ASameNameWithAnotherAliasThatIsNotRequiredIsWrittenAgain()
    {
        var usings = new List<UsingNamespace>
        {
            new UsingNamespace { Name = "System.Linq" },
            new UsingNamespace { Name = "System.Linq", Alias = "Q" }
        };

        CSharpFile.Start(4);
        CSharpFile.UsingStatements(usings);

        var expected = ExpectedText.Lines("using System.Linq;", "using System.Linq;", "");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}