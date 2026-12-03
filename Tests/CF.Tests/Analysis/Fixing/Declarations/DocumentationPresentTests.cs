using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.Declarations.DocumentationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The word documentationPresent, written through the artifact model: a declaration with no documentation comment gets the
/// comment the model writes, with an empty summary, right above its first token. Whole texts, byte for byte.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DocumentationPresentTests
{
    private static string Sentence { get; } = "This writes a documentation comment with an empty summary. Write it before you commit.";

    private static void AssertWrote(string text, string expected, string artifactType, bool complete)
    {
        var fixedCode = Fix(text, Present(artifactType));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Equal(new string[] { Sentence }, fixedCode.Changes);

        AssertDocumented(fixedCode.Text, artifactType, complete);
    }

    /// <summary>
    /// A class gets the summary the model writes for it, and nothing else, in the line above its first token.
    /// </summary>
    [Fact]
    public void AClassIsGivenAnEmptySummary()
    {
        var text = Lines("namespace N", "{", "    class A", "    {", "    }", "}");
        var expected = Lines("namespace N", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    class A", "    {", "    }", "}");

        AssertWrote(text, expected, "class", false);
    }

    /// <summary>
    /// A method with two parameters and a value gets a summary, a param for each parameter and a returns, each as the model
    /// writes it, with the white space of the line of the method.
    /// </summary>
    [Fact]
    public void AMethodWithTwoParametersAndAValueIsGivenTheStructure()
    {
        var text = Lines("class A", "{", "    int M(int first, string second)", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"first\"></param>", "    /// <param name=\"second\"></param>", "    /// <returns>", "    /// int", "    /// </returns>", "    int M(int first, string second)", "    {", "        return 0;", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A method that returns void gets no returns.
    /// </summary>
    [Fact]
    public void AMethodThatReturnsVoidIsGivenNoReturns()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    void M()", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A method that returns a Task with no value gets no returns.
    /// </summary>
    [Fact]
    public void AMethodThatReturnsATaskIsGivenNoReturns()
    {
        var text = Lines("class A", "{", "    Task M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    Task M()", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A method that returns a Task of a value gets a returns.
    /// </summary>
    [Fact]
    public void AMethodThatReturnsATaskOfAValueIsGivenAReturns()
    {
        var text = Lines("class A", "{", "    Task<int> M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <returns>", "    /// Task of int", "    /// </returns>", "    Task<int> M()", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A generic method gets one typeparam for each type parameter, after the summary and before the first param.
    /// </summary>
    [Fact]
    public void AGenericMethodIsGivenATypeparamForEachTypeParameterBeforeTheParams()
    {
        var text = Lines("class A", "{", "    T Get<T, U>(U key)", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <typeparam name=\"T\"></typeparam>", "    /// <typeparam name=\"U\"></typeparam>", "    /// <param name=\"key\"></param>", "    /// <returns>", "    /// T", "    /// </returns>", "    T Get<T, U>(U key)", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A generic class gets one typeparam for each type parameter after its summary.
    /// </summary>
    [Fact]
    public void AGenericClassIsGivenATypeparamForEachTypeParameter()
    {
        var text = Lines("class A<T, U>", "{", "}");
        var expected = Lines("/// <summary>", "/// <para></para>", "/// </summary>", "/// <typeparam name=\"T\"></typeparam>", "/// <typeparam name=\"U\"></typeparam>", "class A<T, U>", "{", "}");

        AssertWrote(text, expected, "class", false);
    }

    /// <summary>
    /// A parameter written with an at sign is named without it in the comment, as the reader of the code compares it.
    /// </summary>
    [Fact]
    public void AParameterWrittenWithAnAtSignIsDocumentedWithoutIt()
    {
        var text = Lines("class A", "{", "    void M(int @event)", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"event\"></param>", "    void M(int @event)", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A constructor gets a summary and a param for each parameter.
    /// </summary>
    [Fact]
    public void AConstructorIsGivenASummaryAndAParamForEachParameter()
    {
        var text = Lines("class A", "{", "    A(int x)", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\"></param>", "    A(int x)", "    {", "    }", "}");

        AssertWrote(text, expected, "constructor", true);
    }

    /// <summary>
    /// A field gets the summary alone.
    /// </summary>
    [Fact]
    public void AFieldIsGivenAnEmptySummary()
    {
        var text = Lines("class A", "{", "    private int _count;", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    private int _count;", "}");

        AssertWrote(text, expected, "field", false);
    }

    /// <summary>
    /// A property gets the summary and the value the model writes for it.
    /// </summary>
    [Fact]
    public void APropertyIsGivenASummaryAndItsValue()
    {
        var text = Lines("class A", "{", "    public int Count { get; set; }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <value>", "    /// int", "    /// </value>", "    public int Count { get; set; }", "}");

        AssertWrote(text, expected, "property", false);
    }

    /// <summary>
    /// A declaration with attributes gets the comment above its first attribute, never between the attributes and the rest.
    /// </summary>
    [Fact]
    public void ADeclarationWithAttributesIsGivenTheCommentAboveTheFirstAttribute()
    {
        var text = Lines("class A", "{", "    [A]", "    [B(1)]", "    public void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    [A]", "    [B(1)]", "    public void M()", "    {", "    }", "}");

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A property with an attribute is given its comment, though the guard of the tokens refuses it: nothing of its head is
    /// rewritten, so the head does not have to be one the model writes back.
    /// </summary>
    [Fact]
    public void APropertyWithAnAttributeIsDocumentedThoughTheTokenGuardRefusesIt()
    {
        var text = Lines("class A", "{", "    [A]", "    public int Count { get; set; }", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <value>", "    /// int", "    /// </value>", "    [A]", "    public int Count { get; set; }", "}");

        var refused = Fix(text, Access("T-A", "property", "private"));

        Assert.Equal(text, refused.Text);
        Assert.Single(refused.NotFixed);

        AssertWrote(text, expected, "property", false);
    }

    /// <summary>
    /// A file indented with tabs gets a comment indented with the same tabs.
    /// </summary>
    [Fact]
    public void AFileIndentedWithTabsGetsTheCommentWithTabs()
    {
        var text = WithTabs(Lines("class A", "{", "    void M(int x)", "    {", "    }", "}"));
        var expected = WithTabs(Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <param name=\"x\"></param>", "    void M(int x)", "    {", "    }", "}"));

        AssertWrote(text, expected, "method", true);
    }

    /// <summary>
    /// A file whose lines end with a carriage return and a line feed gets a comment whose lines end the same way.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsGetsTheCommentWithThem()
    {
        var text = WithCrLf(Lines("class A", "{", "    int _x;", "}"));
        var expected = WithCrLf(Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    int _x;", "}"));

        AssertWrote(text, expected, "field", false);
    }

    /// <summary>
    /// A declaration on the first line of a file gets its comment above it, in the file's own line ending; when the file has
    /// only that line, the first line ending of the file is none, and a line feed is used.
    /// </summary>
    [Fact]
    public void ADeclarationOnTheFirstLineOfTheFileIsGivenTheComment()
    {
        var crlf = WithCrLf(Lines("class A", "{", "}"));

        AssertWrote(crlf, WithCrLf(Lines("/// <summary>", "/// <para></para>", "/// </summary>", "class A", "{", "}")), "class", false);
        AssertWrote("class A { }", Lines("/// <summary>", "/// <para></para>", "/// </summary>", "class A { }").Replace("\nclass A { }\n", "\nclass A { }"), "class", false);
    }

    /// <summary>
    /// A comment of another kind above the declaration stays where it is, and the documentation goes between it and the
    /// declaration.
    /// </summary>
    [Fact]
    public void ACommentOfAnotherKindAboveTheDeclarationStays()
    {
        var text = Lines("class A", "{", "    // the counter", "    int _x;", "}");
        var expected = Lines("class A", "{", "    // the counter", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    int _x;", "}");

        AssertWrote(text, expected, "field", false);
    }

    /// <summary>
    /// A comment written above a declaration that starts with the very lines the comment of the next declaration starts with
    /// is let through by the proof of the comments: the lines are not mistaken for the lines of the other comment.
    /// </summary>
    [Fact]
    public void ANewCommentThatStartsLikeTheCommentOfTheNextDeclarationIsLetThrough()
    {
        var text = Lines("class A", "{", "    int _x;", "", "    /// <summary>", "    /// The count.", "    /// </summary>", "    int _y;", "}");
        var expected = Lines("class A", "{", "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    int _x;", "", "    /// <summary>", "    /// The count.", "    /// </summary>", "    int _y;", "}");

        AssertWrote(text, expected, "field", false);
    }

    /// <summary>
    /// A declaration that has a documentation comment already is not touched, whichever way the comment is written.
    /// </summary>
    [Fact]
    public void ADeclarationThatHasACommentIsNotTouched()
    {
        var text = Lines("class A", "{", "    /// <summary>The count.</summary>", "    int _x;", "", "    /** The other. */", "    int _y;", "}");

        var fixedCode = Fix(text, Present("field"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A declaration that does not start its line is left alone, and the reason says so.
    /// </summary>
    [Fact]
    public void ADeclarationThatDoesNotStartItsLineIsLeftAlone()
    {
        var text = "class C { [A] public void M() {} }";

        var fixedCode = Fix(text, Present("method"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the declaration does not start its line", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A declaration the model cannot read, such as a field that declares two variables, is left alone with the reason the
    /// reading gives.
    /// </summary>
    [Fact]
    public void ADeclarationTheReadingCannotReadIsLeftAloneWithItsReason()
    {
        var text = Lines("class A", "{", "    int a, b;", "}");

        var fixedCode = Fix(text, Present("field"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a fix cannot write `, b` back", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A declaration right after a directive is left alone by the guard of the run, which looks at the place of the new lines.
    /// </summary>
    [Fact]
    public void ADeclarationBesideADirectiveIsLeftAlone()
    {
        var text = Lines("class A", "{", "    #region Fields", "    int _x;", "    #endregion", "}");

        var fixedCode = Fix(text, Present("field"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the place is beside a directive", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// Where the writer of the model and the reader of the code differ on what a method returns, the comment is the reader's:
    /// a ValueTask or a qualified Task returns no value, and the Task inside an async Task is a value.
    /// </summary>
    /// <param name="returnType">The return type of the method, as written.</param>
    /// <param name="returnsValue">Whether the reader of the code asks for a returns element.</param>
    [Theory]
    [InlineData("ValueTask", false)]
    [InlineData("System.Threading.Tasks.Task", false)]
    [InlineData("async Task<Task>", true)]
    [InlineData("ValueTask<int>", true)]
    public void TheCommentIsCompleteAsTheReaderReadsItWhereTheModelAndTheReaderDiffer(string returnType, bool returnsValue)
    {
        var text = Lines("class A", "{", "    " + returnType + " M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Complete("method"));

        Assert.Equal(returnsValue, fixedCode.Text.Contains("/// <returns>"));
        Assert.Empty(fixedCode.NotFixed);

        AssertDocumented(fixedCode.Text, "method", true);
    }
    /// <summary>
    /// A type written over several lines goes into the comment on one line, and the comment is whole and closed; the declaration
    /// keeps its own lines.
    /// </summary>
    [Fact]
    public void ATypeWrittenOverSeveralLinesGoesIntoTheCommentOnOneLine()
    {
        var method = Lines("using System.Collections.Generic;", "class A", "{", "    Dictionary<", "        string,", "        int> M()", "    {", "        return null;", "    }", "}");
        var methodOnOneLine = Lines("using System.Collections.Generic;", "class A", "{", "    Dictionary<string, int> M()", "    {", "        return null;", "    }", "}");
        var property = Lines("using System.Collections.Generic;", "class A", "{", "    Dictionary<", "        string,", "        int> Items { get; set; }", "}");
        var propertyOnOneLine = Lines("using System.Collections.Generic;", "class A", "{", "    Dictionary<string, int> Items { get; set; }", "}");
        var methodComment = new string[] { "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <returns>", "    /// Dictionary of string, int", "    /// </returns>" };
        var propertyComment = new string[] { "    /// <summary>", "    /// <para></para>", "    /// </summary>", "    /// <value>", "    /// Dictionary of string, int", "    /// </value>" };

        AssertWrote(method, Lines("using System.Collections.Generic;", "class A", "{", methodComment[0], methodComment[1], methodComment[2], methodComment[3], methodComment[4], methodComment[5], "    Dictionary<", "        string,", "        int> M()", "    {", "        return null;", "    }", "}"), "method", true);
        AssertWrote(methodOnOneLine, Lines("using System.Collections.Generic;", "class A", "{", methodComment[0], methodComment[1], methodComment[2], methodComment[3], methodComment[4], methodComment[5], "    Dictionary<string, int> M()", "    {", "        return null;", "    }", "}"), "method", true);
        AssertWrote(property, Lines("using System.Collections.Generic;", "class A", "{", propertyComment[0], propertyComment[1], propertyComment[2], propertyComment[3], propertyComment[4], propertyComment[5], "    Dictionary<", "        string,", "        int> Items { get; set; }", "}"), "property", false);
        AssertWrote(propertyOnOneLine, Lines("using System.Collections.Generic;", "class A", "{", propertyComment[0], propertyComment[1], propertyComment[2], propertyComment[3], propertyComment[4], propertyComment[5], "    Dictionary<string, int> Items { get; set; }", "}"), "property", false);
    }

    /// <summary>
    /// A type that holds a comment cannot be said in one line without the comment: the place is left alone and the reason says so.
    /// </summary>
    [Fact]
    public void ATypeThatHoldsACommentIsLeftAlone()
    {
        var text = Lines("using System.Collections.Generic;", "class A", "{", "    Dictionary<string, /* the key */ int> M()", "    {", "        return null;", "    }", "}");

        var fixedCode = Fix(text, Present("method"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a comment sits inside the type the documentation describes", fixedCode.NotFixed[0].Reason);
    }
}