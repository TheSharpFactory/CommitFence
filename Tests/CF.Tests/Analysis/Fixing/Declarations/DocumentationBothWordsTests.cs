using CF.Core.Rules;
using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DocumentationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// A rule that asks two words of the same place for the same change: documentationPresent and documentationComplete on a
/// method or a constructor with no comment give two steps that write the same edits, which count once. Two steps whose edits
/// overlap and differ are still refused.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DocumentationBothWordsTests
{
    private static RuleDefinition PresentAndComplete(string artifactType)
    {
        var require = Conditions(Condition("documentationPresent", Comparison.Is, Flag(true)), Condition("documentationComplete", Comparison.Is, Flag(true)));

        return Requiring("T-DOC", artifactType, NoConditions, require);
    }

    /// <summary>
    /// A method with no comment gets one comment and one sentence, though both words ask for it.
    /// </summary>
    [Fact]
    public void AMethodWithNoCommentGetsOneCommentForBothWords()
    {
        var text = Lines("class A", "{", "    int M(int x)", "    {", "        return x;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\"></param>", "    /// <returns>", "    /// int", "    /// </returns>", "    int M(int x)", "    {", "        return x;", "    }", "}");

        var fixedCode = Fix(text, PresentAndComplete("method"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(new string[] { "This writes a documentation comment with an empty summary. Write it before you commit." }, fixedCode.Changes);

        AssertDocumented(fixedCode.Text, "method", true);
    }

    /// <summary>
    /// A constructor with no comment gets one comment and one sentence, though both words ask for it.
    /// </summary>
    [Fact]
    public void AConstructorWithNoCommentGetsOneCommentForBothWords()
    {
        var text = Lines("class A", "{", "    A(int x)", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\"></param>", "    A(int x)", "    {", "    }", "}");

        var fixedCode = Fix(text, PresentAndComplete("constructor"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(new string[] { "This writes a documentation comment with an empty summary. Write it before you commit." }, fixedCode.Changes);

        AssertDocumented(fixedCode.Text, "constructor", true);
    }

    /// <summary>
    /// Two steps of one place that write overlapping edits which are not the same are refused, and the text comes back.
    /// </summary>
    [Fact]
    public void TwoStepsWithOverlappingEditsThatDifferAreRefused()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var catalog = Catalog(new InsertingWriter("documentationPresent", "/// <summary>One.</summary>"), new InsertingWriter("documentationComplete", "/// <summary>Two.</summary>"));

        var fixedCode = Fix(FileOf(text), PresentAndComplete("method"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.Changes);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the changes for this place overlap each other", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// Two steps of one place that write the same edit are taken once: the text has the insertion one time.
    /// </summary>
    [Fact]
    public void TwoStepsWithTheSameEditAreTakenOnce()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>One.</summary>", "    void M()", "    {", "    }", "}");
        var catalog = Catalog(new InsertingWriter("documentationPresent", "/// <summary>One.</summary>"), new InsertingWriter("documentationComplete", "/// <summary>One.</summary>"));

        var fixedCode = Fix(FileOf(text), PresentAndComplete("method"), catalog);

        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
    }

    /// <summary>
    /// Three methods with no comment get three comments and the sentence about them once.
    /// </summary>
    [Fact]
    public void ThreeMethodsWithNoCommentGetTheSentenceOnce()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "", "    void N()", "    {", "    }", "", "    void O()", "    {", "    }", "}");

        var fixedCode = Fix(text, Present("method"));

        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(3, fixedCode.Fixed.Count);
        Assert.Equal(new string[] { "This writes a documentation comment with an empty summary. Write it before you commit." }, fixedCode.Changes);
    }
}