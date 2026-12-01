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
    /// The first keyword of a declaration, followed by a comment, cannot be taken out: the declaration then starts after the comment,
    /// and the proof that reads the place again, which looks for it where it started, does not find it. The text is left as it was.
    /// </summary>
    [Fact]
    public void AFirstKeywordFollowedByACommentIsLeftAloneBecauseTheDeclarationWouldStartElsewhere()
    {
        var text = Lines("class A", "{", "    public /* lifetime */ static int x;", "}");

        var fixedCode = Fix(text, Access("T-A", "field", "none"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the fix did not keep the code as it was: the place at line 3 cannot be read again", fixedCode.NotFixed[0].Reason);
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
}