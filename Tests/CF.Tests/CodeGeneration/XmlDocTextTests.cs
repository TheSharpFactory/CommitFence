using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the writer gives for documentation comments (XmlDocs.cs).
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class XmlDocTextTests
{
    /// <summary>
    /// A summary is three lines at the current indentation.
    /// </summary>
    [Fact]
    public void ASummaryIsThreeLinesAtTheCurrentIndentation()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.XmlSummary("Adds the things up.");

        var expected = ExpectedText.Lines("    /// <summary>", "    /// Adds the things up.", "    /// </summary>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A summary that is null, empty or blank writes nothing.
    /// </summary>
    [Fact]
    public void ASummaryThatIsNullEmptyOrBlankWritesNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.XmlSummary(null);
        CSharpFile.XmlSummary(string.Empty);
        CSharpFile.XmlSummary("   ");

        Assert.Equal(string.Empty, CSharpFile.ToString());
    }

    /// <summary>
    /// The tags with a name write the name in an attribute, and the others write their text between the tags.
    /// </summary>
    [Fact]
    public void TheTagsWriteTheirNamesAndTheirText()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.XmlParam("count", "How many there are.");
        CSharpFile.XmlTypeParam("TItem", "The kind of item.");
        CSharpFile.XmlReturns("The total.");
        CSharpFile.XmlValue("The size.");
        CSharpFile.XmlRemarks("Handle with care.");
        CSharpFile.XmlExample("Run it twice.");
        CSharpFile.XmlException("ArgumentException", "When the count is below zero.");

        var expected = ExpectedText.Lines(
            "    /// <param name=\"count\">How many there are.</param>",
            "    /// <typeparam name=\"TItem\">The kind of item.</typeparam>",
            "    /// <returns>The total.</returns>",
            "    /// <value>The size.</value>",
            "    /// <remarks>Handle with care.</remarks>",
            "    /// <example>Run it twice.</example>",
            "    /// <exception cref=\"ArgumentException\">When the count is below zero.</exception>");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The tags with no text of their own and the free line write what they are given.
    /// </summary>
    [Fact]
    public void TheSeeAlsoInheritDocAndFreeLineTagsWriteWhatTheyAreGiven()
    {
        CSharpFile.Start(4);
        CSharpFile.Indent();
        CSharpFile.XmlSeeAlso("Other.Method");
        CSharpFile.XmlInheritDoc();
        CSharpFile.XmlInheritDoc("Base.Member");
        CSharpFile.XmlLine("a free line of text");

        var expected = ExpectedText.Lines(
            "    /// <seealso cref=\"Other.Method\"/>",
            "    /// <inheritdoc/>",
            "    /// <inheritdoc cref=\"Base.Member\"/>",
            "    /// a free line of text");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}