using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NameRules;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The proof that every rewritten name keeps its meaning stops a wrong write of each of the three new words, here by a plain form
/// or a writer written for the test that declares its tokens exactly: only the proof of the meaning can stop it.
/// </summary>
public sealed class NameWordProofTests
{
    /// <summary>
    /// A plain form that writes new Other() for a new() whose type is Person is stopped: the type written is not the type the
    /// creation had, though the text parses and the tokens are the ones declared.
    /// </summary>
    [Fact]
    public void ACreationWrittenWithAnotherTypeIsStopped()
    {
        var text = Lines("class Person", "{", "}", "", "class Other", "{", "}", "", "class A", "{", "    private Person _p = new();", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new WrongCreationForm()));

        var fixedCode = Fix(FileOf(text), ForbidKind("T-A", "target-typed-new"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(11, fixedCode.NotFixed[0].Line);
        Assert.Equal("the fix did not keep the code as it was: the type written for the creation at line 11 would mean another type", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A plain form that writes HasValue of another variable is stopped: the value compared is not the one the comparison had.
    /// </summary>
    [Fact]
    public void AHasValueOnAnotherVariableIsStopped()
    {
        var text = Lines("class A", "{", "    bool M(int? a, int? b)", "    {", "        return a != null;", "    }", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new WrongHasValueForm()));

        var fixedCode = Fix(FileOf(text), ForbidKind("T-A", "null-comparison"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal("the fix did not keep the code as it was: the name `a` at line 5 would mean something else", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A plain form that writes a.HasValue for a == null is stopped: the comparison would say the opposite.
    /// </summary>
    [Fact]
    public void AHasValueThatSaysTheOppositeIsStopped()
    {
        var text = Lines("class A", "{", "    bool M(int? a)", "    {", "        return a == null;", "    }", "}");
        var catalog = CatalogOf(Writers(), PlainForms(new OppositeHasValueForm()));

        var fixedCode = Fix(FileOf(text), ForbidKind("T-A", "null-comparison"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the fix did not keep the code as it was: the comparison at line 5 would say the opposite", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A writer that renames the counter but not its last use is stopped: the use left behind now binds to the field of the
    /// same name, the text parses, and it means something else.
    /// </summary>
    [Fact]
    public void ACounterRenamedWithoutOneOfItsUsesIsStopped()
    {
        var text = Lines("class A", "{", "    private int n;", "", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            Use(n);", "        }", "    }", "}");
        var catalog = CatalogOf(Writers(new ForgetfulCounterWriter()), PlainForms());

        var fixedCode = Fix(FileOf(text), LoopCounterIs("T-A", "i"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(11, fixedCode.NotFixed[0].Line);
        Assert.Equal("the fix did not keep the code as it was: the name `n` at line 13 would mean something else", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The same writer where nothing else has the name of the counter: the use left behind binds to nothing, so the text is
    /// stopped as one that cannot be resolved.
    /// </summary>
    [Fact]
    public void ACounterRenamedWithoutOneOfItsUsesIsStoppedWhenTheUseBindsToNothing()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            n = 5;", "        }", "    }", "}");
        var catalog = CatalogOf(Writers(new ForgetfulCounterWriter()), PlainForms());

        var fixedCode = Fix(FileOf(text), LoopCounterIs("T-A", "i"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the fix did not keep the code as it was: the name `n` at line 7 cannot be resolved", fixedCode.NotFixed[0].Reason);
    }
}