using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DocumentationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The word documentationComplete, written through the artifact model: a method or a constructor with no comment gets the whole
/// comment; one with a comment gets only what the comment lacks, each as lines of its own with the indentation and the line
/// ending of the comment's own lines, and nothing that is there moves or changes. Whole texts, byte for byte.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DocumentationCompleteTests
{
    private static void AssertCompleted(string text, string expected, string sentence, string artifactType)
    {
        var fixedCode = Fix(text, Complete(artifactType));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(new string[] { sentence }, fixedCode.Changes);

        AssertDocumented(fixedCode.Text, artifactType, true);
    }

    private static void AssertLeftAlone(string text, string artifactType, string reason)
    {
        var fixedCode = Fix(text, Complete(artifactType));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.Changes);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A method with no comment gets the whole comment, the same as documentationPresent gives, and its sentence.
    /// </summary>
    [Fact]
    public void AMethodWithNoCommentIsGivenTheWholeComment()
    {
        var text = Lines("class A", "{", "    int M(int x)", "    {", "        return x;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\"></param>", "    /// <returns>", "    /// int", "    /// </returns>", "    int M(int x)", "    {", "        return x;", "    }", "}");

        AssertCompleted(text, expected, "This writes a documentation comment with an empty summary. Write it before you commit.", "method");
    }

    /// <summary>
    /// A comment with a summary and one of two params gets the other, in its place before the returns, and keeps every byte it had.
    /// </summary>
    [Fact]
    public void AMissingParamIsAddedBeforeTheReturns()
    {
        var text = Lines("class A", "{", "    /// <summary>Adds  two numbers.</summary>", "    /// <param name=\"first\">The left number.</param>", "    /// <returns>The sum.</returns>", "    int Add(int first, int second)", "    {", "        return first + second;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>Adds  two numbers.</summary>", "    /// <param name=\"first\">The left number.</param>", "    /// <param name=\"second\"></param>", "    /// <returns>The sum.</returns>", "    int Add(int first, int second)", "    {", "        return first + second;", "    }", "}");

        AssertCompleted(text, expected, "This adds `param` for `second` to the documentation, with no words. Write it before you commit.", "method");
    }

    /// <summary>
    /// A comment with no summary gets one at its top, as the model writes it.
    /// </summary>
    [Fact]
    public void ACommentWithNoSummaryGetsOneAtTheTop()
    {
        var text = Lines("class A", "{", "    /// <param name=\"x\">The number.</param>", "    void M(int x)", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\">The number.</param>", "    void M(int x)", "    {", "    }", "}");

        AssertCompleted(text, expected, "This adds `summary` to the documentation, with no words. Write it before you commit.", "method");
    }

    /// <summary>
    /// A generic method whose comment has no typeparam gets one for each type parameter, before the returns.
    /// </summary>
    [Fact]
    public void AGenericMethodWithNoTypeparamGetsOneForEachTypeParameter()
    {
        var text = Lines("class A", "{", "    /// <summary>Gets one.</summary>", "    /// <returns>It.</returns>", "    T Get<T, U>()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>Gets one.</summary>", "    /// <typeparam name=\"T\"></typeparam>", "    /// <typeparam name=\"U\"></typeparam>", "    /// <returns>It.</returns>", "    T Get<T, U>()", "    {", "    }", "}");

        AssertCompleted(text, expected, "This adds `typeparam` for `T` and `U` to the documentation, with no words. Write them before you commit.", "method");
    }

    /// <summary>
    /// A comment with no returns gets it at its end, and the params that are missing go before it.
    /// </summary>
    [Fact]
    public void AMissingReturnsAndParamAreAddedAtTheEndOfTheComment()
    {
        var text = Lines("class A", "{", "    /// <summary>Counts.</summary>", "    /// <remarks>Slowly.</remarks>", "    int Count(string name)", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>Counts.</summary>", "    /// <remarks>Slowly.</remarks>", "    /// <param name=\"name\"></param>", "    /// <returns>", "    /// int", "    /// </returns>", "    int Count(string name)", "    {", "        return 0;", "    }", "}");

        AssertCompleted(text, expected, "This adds `param` for `name` and `returns` to the documentation, with no words. Write them before you commit.", "method");
    }

    /// <summary>
    /// A comment that has only a returns gets the summary above it: the summary and the returns share the place at the top.
    /// </summary>
    [Fact]
    public void ACommentThatIsOnlyAReturnsGetsTheSummaryAboveIt()
    {
        var text = Lines("class A", "{", "    /// <returns>The count.</returns>", "    int Count()", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <returns>The count.</returns>", "    int Count()", "    {", "        return 0;", "    }", "}");

        AssertCompleted(text, expected, "This adds `summary` to the documentation, with no words. Write it before you commit.", "method");
    }

    /// <summary>
    /// A constructor in a file with tabs and carriage returns gets the missing params with the tabs and the line ending of the
    /// lines of its own comment.
    /// </summary>
    [Fact]
    public void AConstructorInAFileWithTabsAndCarriageReturnsGetsItsParamsTheSameWay()
    {
        var text = WithCrLf(WithTabs(Lines("class A", "{", "    /// <summary>Makes one.</summary>", "    A(int first, int second)", "    {", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("class A", "{", "    /// <summary>Makes one.</summary>", "    /// <param name=\"first\"></param>", "    /// <param name=\"second\"></param>", "    A(int first, int second)", "    {", "    }", "}")));

        AssertCompleted(text, expected, "This adds `param` for `first` and `second` to the documentation, with no words. Write them before you commit.", "constructor");
    }

    /// <summary>
    /// A comment that sits between the attributes and the modifiers is completed where it stands.
    /// </summary>
    [Fact]
    public void ACommentBetweenTheAttributesAndTheModifiersIsCompletedWhereItStands()
    {
        var text = Lines("class A", "{", "    [A]", "    /// <summary>Counts.</summary>", "    public int Count()", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    [A]", "    /// <summary>Counts.</summary>", "    /// <returns>", "    /// int", "    /// </returns>", "    public int Count()", "    {", "        return 0;", "    }", "}");

        AssertCompleted(text, expected, "This adds `returns` to the documentation, with no words. Write it before you commit.", "method");
    }

    /// <summary>
    /// A comment with an inheritdoc is complete as it is: there is nothing to fix.
    /// </summary>
    [Fact]
    public void ACommentWithAnInheritdocIsLeftAsItIs()
    {
        var text = Lines("class A", "{", "    /// <inheritdoc/>", "    public override int GetHashCode()", "    {", "        return 0;", "    }", "}");

        var fixedCode = Fix(text, Complete("method"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A comment written between the slash and two stars is left alone, and the reason says so.
    /// </summary>
    [Fact]
    public void ACommentWrittenBetweenSlashStarStarAndStarSlashIsLeftAlone()
    {
        var text = Lines("class A", "{", "    /** <summary>Counts.</summary> */", "    public int Count()", "    {", "        return 0;", "    }", "}");

        AssertLeftAlone(text, "method", "the documentation comment is written between /** and */");
    }

    /// <summary>
    /// A comment above the attributes and another below them are two pieces, and the place is left alone.
    /// </summary>
    [Fact]
    public void ACommentInTwoPiecesIsLeftAlone()
    {
        var text = Lines("class A", "{", "    /// <summary>Counts.</summary>", "    [A]", "    /// <remarks>Slowly.</remarks>", "    public int Count()", "    {", "        return 0;", "    }", "}");

        AssertLeftAlone(text, "method", "the documentation comment is in two pieces: above the attributes and below them");
    }

    /// <summary>
    /// A comment whose XML does not parse is left alone.
    /// </summary>
    [Fact]
    public void ACommentWhoseXmlDoesNotParseIsLeftAlone()
    {
        var text = Lines("class A", "{", "    /// <summary>Counts.", "    public int Count()", "    {", "        return 0;", "    }", "}");

        AssertLeftAlone(text, "method", "the documentation comment is not well-formed XML");
    }

    /// <summary>
    /// A comment that is complete is not touched, and no place is reported.
    /// </summary>
    [Fact]
    public void ACompleteCommentIsNotTouched()
    {
        var text = Lines("class A", "{", "    /// <summary>Counts.</summary>", "    /// <returns>The count.</returns>", "    public int Count()", "    {", "        return 0;", "    }", "}");

        var fixedCode = Fix(text, Complete("method"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }
    /// <summary>
    /// A comment with a summary, on a method whose type is written over several lines, gets a returns on one line and closed.
    /// </summary>
    [Fact]
    public void AReturnsForATypeWrittenOverSeveralLinesIsOnOneLineAndClosed()
    {
        var text = Lines("using System.Collections.Generic;", "class A", "{", "    /// <summary>Gets items.</summary>", "    Dictionary<", "        string,", "        int> M()", "    {", "        return null;", "    }", "}");
        var textOnOneLine = Lines("using System.Collections.Generic;", "class A", "{", "    /// <summary>Gets items.</summary>", "    Dictionary<string, int> M()", "    {", "        return null;", "    }", "}");
        var returns = new string[] { "    /// <returns>", "    /// Dictionary of string, int", "    /// </returns>" };
        var expected = Lines("using System.Collections.Generic;", "class A", "{", "    /// <summary>Gets items.</summary>", returns[0], returns[1], returns[2], "    Dictionary<", "        string,", "        int> M()", "    {", "        return null;", "    }", "}");
        var expectedOnOneLine = Lines("using System.Collections.Generic;", "class A", "{", "    /// <summary>Gets items.</summary>", returns[0], returns[1], returns[2], "    Dictionary<string, int> M()", "    {", "        return null;", "    }", "}");
        var sentence = "This adds `returns` to the documentation, with no words. Write it before you commit.";

        AssertCompleted(text, expected, sentence, "method");
        AssertCompleted(textOnOneLine, expectedOnOneLine, sentence, "method");
    }

    /// <summary>
    /// A comment that does not start its line is not completed below: the lines would take the white space of the line it is on.
    /// </summary>
    [Fact]
    public void ACommentThatDoesNotStartItsLineIsNotCompletedBelow()
    {
        var text = Lines("class A { /// <summary>Counts.</summary>", "    int Count(int x)", "    {", "        return x;", "    }", "}");

        AssertLeftAlone(text, "method", "the documentation comment does not start its line");
    }
}