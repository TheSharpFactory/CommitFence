using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the documentation comments the generator writes for methods, constructors, properties, fields and classes. For each,
/// a summary that is null and one that is an empty list write nothing, and one that holds a single empty line writes a
/// summary with an empty paragraph.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class XmlCommentWriterTests
{
    private static string EmptySummaryLines { get; } = ExpectedText.Lines("", "/// <summary>", "/// <para></para>", "/// </summary>");

    /// <summary>
    /// A method with a null summary or an empty list of summary lines writes no comment.
    /// </summary>
    [Fact]
    public void AMethodWithoutSummaryLinesWritesNoComment()
    {
        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(new MethodDeclaration { Name = "A", Summary = null });
        CSharpFile.MethodXmlComment(new MethodDeclaration { Name = "B", Summary = new List<string>() });

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// A method whose summary is one empty line writes a summary with an empty paragraph, then the returns tag.
    /// </summary>
    [Fact]
    public void AMethodWithOneEmptySummaryLineWritesAnEmptyParagraph()
    {
        var method = new MethodDeclaration { Name = "Quiet", Summary = new List<string> { "" }, ReturnType = TypeInfo.Int };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = EmptySummaryLines + ExpectedText.Lines("/// <returns>", "/// int", "/// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method writes its summary lines, its parameters with their descriptions and a returns tag with the description of
    /// the return type that is set.
    /// </summary>
    [Fact]
    public void AMethodWritesItsSummaryItsParametersAndItsReturnsTag()
    {
        var method = new MethodDeclaration
        {
            Name = "Add",
            ReturnType = TypeInfo.Int,
            ReturnTypeForComments = "The sum.",
            Summary = new List<string> { "Adds two numbers.", "Overflow wraps." },
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "first", ParamType = "int", Description = "The left number." },
                new MethodParameter { Name = "second", ParamType = "int", Description = "The right number." },
                new MethodParameter { Name = "third", ParamType = "int" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Adds two numbers.</para>",
            "/// <para>Overflow wraps.</para>",
            "/// </summary>",
            "/// <param name=\"first\">The left number.</param>",
            "/// <param name=\"second\">The right number.</param>",
            "/// <param name=\"third\"></param>",
            "/// <returns>",
            "/// The sum.",
            "/// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method that returns void writes the summary and no returns tag.
    /// </summary>
    [Fact]
    public void AVoidMethodWithoutParametersWritesNoReturnsTag()
    {
        var method = new MethodDeclaration
        {
            Name = "Reset",
            Summary = new List<string> { "Starts over." },
            ReturnType = TypeInfo.Void
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Starts over.</para>",
            "/// </summary>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method that returns void writes its summary and its parameters, and no returns tag.
    /// </summary>
    [Fact]
    public void AVoidMethodWithParametersWritesTheParametersAndNoReturnsTag()
    {
        var method = new MethodDeclaration
        {
            Name = "Restart",
            Summary = new List<string> { "Starts over from a point." },
            ReturnType = TypeInfo.Void,
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "point", ParamType = "int", Description = "Where to start." } }
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Starts over from a point.</para>",
            "/// </summary>",
            "/// <param name=\"point\">Where to start.</param>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method that returns a Task without a value writes the summary and no returns tag.
    /// </summary>
    [Fact]
    public void ATaskMethodWritesNoReturnsTag()
    {
        var method = new MethodDeclaration
        {
            Name = "Save",
            Summary = new List<string> { "Saves the file." },
            ReturnType = TypeInfo.Task
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Saves the file.</para>",
            "/// </summary>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that returns nothing writes the summary and no returns tag.
    /// </summary>
    [Fact]
    public void AnAsyncMethodThatReturnsNothingWritesNoReturnsTag()
    {
        var method = new MethodDeclaration
        {
            Name = "Wait",
            Summary = new List<string> { "Waits for the file." },
            IsAsync = true,
            ReturnType = TypeInfo.Void
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Waits for the file.</para>",
            "/// </summary>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An async method that returns a value writes a returns tag with the type of the value, not the Task around it.
    /// </summary>
    [Fact]
    public void AnAsyncMethodWithAValueWritesAReturnsTagWithTheTypeOfTheValue()
    {
        var method = new MethodDeclaration
        {
            Name = "Count",
            Summary = new List<string> { "Counts the lines." },
            IsAsync = true,
            ReturnType = TypeInfo.Int
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Counts the lines.</para>",
            "/// </summary>",
            "/// <returns>",
            "/// int",
            "/// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A method that returns a value writes a returns tag with its type.
    /// </summary>
    [Fact]
    public void AMethodThatReturnsAValueWritesAReturnsTagWithItsType()
    {
        var method = new MethodDeclaration
        {
            Name = "Describe",
            Summary = new List<string> { "Describes the file." },
            ReturnType = TypeInfo.String
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Describes the file.</para>",
            "/// </summary>",
            "/// <returns>",
            "/// string",
            "/// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// With no description for the comment, the return type is written in words: "of" for the opening angle bracket and
    /// nothing for the closing one.
    /// </summary>
    [Fact]
    public void TheReturnTypeIsWrittenInWordsWhenNoDescriptionIsSet()
    {
        var method = new MethodDeclaration
        {
            Name = "Index",
            Summary = new List<string> { "Builds an index." },
            ReturnType = new TypeInfo("Dictionary<string, List<Widget>>")
        };

        CSharpFile.Start(4);
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Builds an index.</para>",
            "/// </summary>",
            "/// <returns>",
            "/// Dictionary of string, List of Widget",
            "/// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A comment inside a block is indented, except the empty line before it.
    /// </summary>
    [Fact]
    public void ACommentInsideABlockIsIndentedExceptItsFirstEmptyLine()
    {
        var method = new MethodDeclaration
        {
            Name = "Probe",
            Summary = new List<string> { "Looks inside." },
            ReturnType = TypeInfo.Bool,
            Parameters = new List<MethodParameter> { new MethodParameter { Name = "depth", ParamType = "int", Description = "How far." } }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenBlock();
        CSharpFile.OpenBlock();
        CSharpFile.MethodXmlComment(method);

        var expected = ExpectedText.Lines(
            "{",
            "    {",
            "",
            "        /// <summary>",
            "        /// <para>Looks inside.</para>",
            "        /// </summary>",
            "        /// <param name=\"depth\">How far.</param>",
            "        /// <returns>",
            "        /// bool",
            "        /// </returns>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor with a null summary or an empty list of summary lines writes no comment.
    /// </summary>
    [Fact]
    public void AConstructorWithoutSummaryLinesWritesNoComment()
    {
        CSharpFile.Start(4);
        CSharpFile.ConstructorXmlComment(new ConstructorDeclaration { Name = "A", Summary = null });
        CSharpFile.ConstructorXmlComment(new ConstructorDeclaration { Name = "B", Summary = new List<string>() });

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor whose summary is one empty line writes a summary with an empty paragraph and no returns tag.
    /// </summary>
    [Fact]
    public void AConstructorWithOneEmptySummaryLineWritesAnEmptyParagraph()
    {
        var constructor = new ConstructorDeclaration { Name = "Quiet", Summary = new List<string> { "" } };

        CSharpFile.Start(4);
        CSharpFile.ConstructorXmlComment(constructor);

        Assert.Equal(EmptySummaryLines, CSharpFile.ToString());
    }

    /// <summary>
    /// A constructor writes its summary lines and its parameters, and no returns tag.
    /// </summary>
    [Fact]
    public void AConstructorWritesItsSummaryAndItsParametersAndNoReturnsTag()
    {
        var constructor = new ConstructorDeclaration
        {
            Name = "Gate",
            Summary = new List<string> { "Opens a gate." },
            Parameters = new List<MethodParameter>
            {
                new MethodParameter { Name = "width", ParamType = "int", Description = "Metres across." },
                new MethodParameter { Name = "locked", ParamType = "bool", Description = "Starts locked." }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.ConstructorXmlComment(constructor);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Opens a gate.</para>",
            "/// </summary>",
            "/// <param name=\"width\">Metres across.</param>",
            "/// <param name=\"locked\">Starts locked.</param>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A property with a null summary or an empty list of summary lines writes no comment.
    /// </summary>
    [Fact]
    public void APropertyWithoutSummaryLinesWritesNoComment()
    {
        CSharpFile.Start(4);
        CSharpFile.PropXmlComment(new PropertyDeclaration { Name = "A", Summary = null });
        CSharpFile.PropXmlComment(new PropertyDeclaration { Name = "B", Summary = new List<string>() });

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// A property whose summary is one empty line writes a summary with an empty paragraph, then the value tag.
    /// </summary>
    [Fact]
    public void APropertyWithOneEmptySummaryLineWritesAnEmptyParagraph()
    {
        var prop = new PropertyDeclaration { Name = "Quiet", Summary = new List<string> { "" }, ReturnType = TypeInfo.Long };

        CSharpFile.Start(4);
        CSharpFile.PropXmlComment(prop);

        var expected = EmptySummaryLines + ExpectedText.Lines("/// <value>", "/// long", "/// </value>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A property writes a value tag, not a returns tag, with the description of its type that is set.
    /// </summary>
    [Fact]
    public void APropertyWritesAValueTagWithTheDescriptionThatIsSet()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Tint",
            Summary = new List<string> { "The tint." },
            ReturnType = TypeInfo.String,
            ReturnTypeForComments = "A colour name."
        };

        CSharpFile.Start(4);
        CSharpFile.PropXmlComment(prop);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>The tint.</para>",
            "/// </summary>",
            "/// <value>",
            "/// A colour name.",
            "/// </value>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A field with a null summary or an empty list of summary lines writes no comment.
    /// </summary>
    [Fact]
    public void AFieldWithoutSummaryLinesWritesNoComment()
    {
        CSharpFile.Start(4);
        CSharpFile.FieldXmlComment(new FieldDeclaration { Name = "A", Summary = null });
        CSharpFile.FieldXmlComment(new FieldDeclaration { Name = "B", Summary = new List<string>() });

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// A field whose summary is one empty line writes a summary with an empty paragraph.
    /// </summary>
    [Fact]
    public void AFieldWithOneEmptySummaryLineWritesAnEmptyParagraph()
    {
        var field = new FieldDeclaration { Name = "_quiet", Summary = new List<string> { "" } };

        CSharpFile.Start(4);
        CSharpFile.FieldXmlComment(field);

        Assert.Equal(EmptySummaryLines, CSharpFile.ToString());
    }

    /// <summary>
    /// A class with a null summary or an empty list of summary lines writes no comment before the class.
    /// </summary>
    [Fact]
    public void AClassWithoutSummaryLinesWritesNoComment()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(new ClassDeclaration { Name = "First", Summary = null });
        CSharpFile.CloseClass();
        CSharpFile.OpenClass(new ClassDeclaration { Name = "Second", Summary = new List<string>() });

        var expected = ExpectedText.Lines("public class First", "{", "}", "public class Second", "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A class whose summary is one empty line writes a summary with an empty paragraph before the class.
    /// </summary>
    [Fact]
    public void AClassWithOneEmptySummaryLineWritesAnEmptyParagraph()
    {
        var declaration = new ClassDeclaration { Name = "Quiet", Summary = new List<string> { "" } };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        var expected = EmptySummaryLines + ExpectedText.Lines("public class Quiet", "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A class with several summary lines writes one paragraph for each.
    /// </summary>
    [Fact]
    public void AClassWritesOneParagraphForEachSummaryLine()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Loud",
            Summary = new List<string> { "First thing.", "Second thing.", "Third thing." }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>First thing.</para>",
            "/// <para>Second thing.</para>",
            "/// <para>Third thing.</para>",
            "/// </summary>",
            "public class Loud",
            "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}