using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The text of the person stays as it is, byte for byte, but for the keyword that changes: the layout of the model's writer never
/// reaches the file.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclarationLayoutTests
{
    /// <summary>
    /// A method whose parameters run over four lines, with a comment after its modifiers, tabs and carriage returns, keeps every
    /// byte but the keyword.
    /// </summary>
    [Fact]
    public void EveryByteButTheKeywordStaysInAMethodWithTabsCommentsAndLongParameters()
    {
        var text = WithCrLf(Lines("class A", "{", "\t// the way out", "\tinternal /* kept */ static int Run(", "\t\tint first,", "\t\tint second,", "\t\tstring third,", "\t\tbool fourth)", "\t{", "\t\treturn first;", "\t}", "}"));
        var expected = text.Replace("internal /* kept */", "public /* kept */");

        var fixedCode = Fix(text, Access("T-A", "method", "public"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new string[] { "This changes the access of the method `Run` from internal to public." }, fixedCode.Changes);
    }

    /// <summary>
    /// A keyword taken out leaves the comment after it where it was.
    /// </summary>
    [Fact]
    public void ACommentAfterAKeywordThatGoesStaysWhereItIs()
    {
        var text = Lines("class A", "{", "    [A] public /* lifetime */ static int M()", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    [A] /* lifetime */ static int M()", "    {", "        return 0;", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "method", "none"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// The first keyword of a declaration, followed by a comment, is taken out and the comment stays untouched: the declaration
    /// starts at the next token, and the place is found there when it is read again.
    /// </summary>
    [Fact]
    public void AFirstKeywordFollowedByACommentIsTakenOutAndTheCommentStays()
    {
        var text = Lines("class A", "{", "    public /* lifetime */ static int x;", "}");
        var expected = Lines("class A", "{", "    /* lifetime */ static int x;", "}");

        var fixedCode = Fix(text, Access("T-A", "field", "none"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A first keyword alone on its line goes with its line, whatever the indentation of the next line is.
    /// </summary>
    [Fact]
    public void AFirstKeywordAloneOnItsLineGoesWithItsLineWhateverTheNextLineIsIndentedWith()
    {
        var text = Lines("class A", "{", "    public", "            void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "            void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "method", "none"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A first keyword put in before a comment that stands before the declaration is written after the comment, where the
    /// declaration starts, and the place is found there.
    /// </summary>
    [Fact]
    public void AKeywordPutInAtTheStartOfADeclarationBelongsToTheDeclaration()
    {
        var text = Lines("class A", "{", "    /* lifetime */ int x;", "}");
        var expected = Lines("class A", "{", "    /* lifetime */ private int x;", "}");

        var fixedCode = Fix(text, Access("T-A", "field", "private"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A keyword that stands alone on its line goes with the line, and the next line does not move up into another.
    /// </summary>
    [Fact]
    public void AKeywordOnALineOfItsOwnTakesTheLineWithIt()
    {
        var text = WithCrLf(Lines("class A", "{", "    public", "    void M()", "    {", "    }", "}"));
        var expected = WithCrLf(Lines("class A", "{", "    void M()", "    {", "    }", "}"));

        var fixedCode = Fix(text, Access("T-A", "method", "none"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A keyword put in lands before the type the method returns, never inside the attribute before it.
    /// </summary>
    [Fact]
    public void AKeywordIsPutInBeforeTheReturnTypeAndNotInsideTheAttribute()
    {
        var text = Lines("class A", "{", "    [A(typeof(int))] int M()", "    {", "        return 0;", "    }", "}");
        var expected = Lines("class A", "{", "    [A(typeof(int))] private int M()", "    {", "        return 0;", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "method", "private"));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A comment between the two keywords that go is never moved or removed: the place is left alone and the reason says so.
    /// </summary>
    [Fact]
    public void ACommentBetweenTwoKeywordsThatGoLeavesThePlaceAlone()
    {
        var text = Lines("class A", "{", "    protected /* both */ internal int x;", "}");

        var fixedCode = Fix(text, Access("T-A", "field", "private"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a comment sits between the modifiers", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A declaration right after a region directive is left alone by the refusal of the run, which sees the keyword put in
    /// before the first token of the declaration.
    /// </summary>
    [Fact]
    public void ADeclarationRightAfterARegionDirectiveIsLeftAlone()
    {
        var text = Lines("class A", "{", "    #region Fields", "    int _x;", "    #endregion", "}");

        var fixedCode = Fix(text, Access("T-A", "field", "private"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the place is beside a directive", fixedCode.NotFixed[0].Reason);
    }
    /// <summary>
    /// A documentation comment between two keywords is a comment like any other: it is never taken away, so the access that needs
    /// both keywords gone is left alone, and the one that needs only one gone is written.
    /// </summary>
    [Fact]
    public void ADocumentationCommentBetweenTwoKeywordsIsKeptLikeAnyOtherComment()
    {
        var text = Lines("class A", "{", "    protected /** both */ internal int _x;", "}");

        var toPrivate = Fix(text, Access("T-A", "field", "private"));
        var toOne = Fix(text, AccessOneOf("T-B", "field", "private", "protected"));

        Assert.Equal(text, toPrivate.Text);
        Assert.Single(toPrivate.NotFixed);
        Assert.Equal("a comment sits between the modifiers", toPrivate.NotFixed[0].Reason);
        Assert.Equal(Lines("class A", "{", "    protected /** both */ int _x;", "}"), toOne.Text);
        Assert.Empty(toOne.NotFixed);
    }
}