using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NameRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The proof that every rewritten name binds to the same symbol stops a wrong write, here by a plain form written for the test.
/// </summary>
public sealed class NameProofTests
{
    /// <summary>
    /// A plain form that drops this. where a parameter of the same name stands makes the name mean the parameter: the text is
    /// stopped, though the tokens are the ones declared, and the original comes back.
    /// </summary>
    [Fact]
    public void AWriteThatMakesANameMeanAnotherSymbolIsStopped()
    {
        var text = Lines("class A", "{", "    private int count;", "    public A(int count)", "    {", "        this.count = count;", "    }", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new BlindThisRemover()));

        var fixedCode = Fix(FileOf(text), ForbidThisAccess("T-A"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(6, fixedCode.NotFixed[0].Line);
        Assert.Equal("the fix did not keep the code as it was: the name `count` at line 6 would mean something else", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The same plain form where the name does not hide is let through: the proof stops a wrong write and nothing else.
    /// </summary>
    [Fact]
    public void ThePlainFormIsLetThroughWhereTheNameMeansTheSameMember()
    {
        var text = Lines("class A", "{", "    private int count;", "    public A()", "    {", "        this.count = 1;", "    }", "}");
        var expected = Lines("class A", "{", "    private int count;", "    public A()", "    {", "        count = 1;", "    }", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new BlindThisRemover()));

        var fixedCode = Fix(FileOf(text), ForbidThisAccess("T-A"), catalog);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A name that does not resolve in either text is not the same symbol: the text is stopped with the reason.
    /// </summary>
    [Fact]
    public void AWriteOnANameThatDoesNotResolveIsStopped()
    {
        var text = Lines("class A", "{", "    public void M()", "    {", "        this.Missing();", "    }", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new BlindThisRemover()));

        var fixedCode = Fix(FileOf(text), ForbidThisAccess("T-A"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the fix did not keep the code as it was: the name `Missing` at line 5 cannot be resolved", fixedCode.NotFixed[0].Reason);
    }
}