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

    /// <summary>
    /// A plain form that writes HasValue on another receiver, another argument or another index than the comparison had is
    /// stopped: the whole value compared must be the same, not only its last name.
    /// </summary>
    /// <param name="member">The method that holds the comparison, on one line.</param>
    /// <param name="operand">The value the plain form writes HasValue on.</param>
    /// <param name="reason">The reason the fix gives.</param>
    [Theory]
    [InlineData("    bool M(Box a, Box b) { return a.Value != null; }", "b.Value", "the fix did not keep the code as it was: the name `a` at line 8 would mean something else")]
    [InlineData("    static int? Get(int n) { return n; }\n    bool M(int a, int b) { return Get(a) != null; }", "Get(b)", "the fix did not keep the code as it was: the name `a` at line 9 would mean something else")]
    [InlineData("    bool M(System.Collections.Generic.List<int?> list) { return list[0] != null; }", "list[1]", "the fix did not keep the code as it was: the value compared at line 8 would mean something else")]
    public void AHasValueOnAnotherValueThanTheComparisonHadIsStopped(string member, string operand, string reason)
    {
        var text = Lines("class Box", "{", "    public int? Value;", "}", string.Empty, "class A", "{", member, "}");
        var catalog = CatalogOf(Writers(), PlainForms(new WrongOperandHasValueForm(operand)));

        var fixedCode = Fix(FileOf(text), ForbidKind("T-A", "null-comparison"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A writer that renames the counter to a name that a variable declared outside the loop, or inside a block of the loop,
    /// already has is stopped: the text parses and every name binds as before, and the loop would not compile.
    /// </summary>
    /// <param name="member">The method body, as it stands in the file.</param>
    [Theory]
    [InlineData("        int i = 10;\n        for(int n = 0; n < 3; n++)\n        {\n            var y = n;\n        }")]
    [InlineData("        for(int n = 0; n < 3; n++)\n        {\n            var y = n;\n            {\n                int i = 10;\n            }\n        }")]
    [InlineData("        for(int n = 0; n < 3; n++)\n        {\n            var y = n;\n        }\n        int i = 10;")]
    public void ACounterRenamedToANameAlreadyDeclaredAroundTheLoopIsStopped(string member)
    {
        var text = Lines("class A", "{", "    void M()", "    {", member, "    }", "}");
        var catalog = CatalogOf(Writers(new BlindCounterWriter()), PlainForms());

        var fixedCode = Fix(FileOf(text), LoopCounterIs("T-A", "i"), catalog);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.StartsWith("the fix did not keep the code as it was: the counter of the loop at line ", fixedCode.NotFixed[0].Reason);
        Assert.EndsWith(" would be called `i`, a name already declared where the loop can see it or inside it", fixedCode.NotFixed[0].Reason);
    }
}