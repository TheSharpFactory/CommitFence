using CF.Core.Fixes;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;
using static CF.Tests.Analysis.Fixing.NameRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the counter of a for loop, fixed through the whole run.
/// </summary>
public sealed class CounterWriterTests
{
    private static FixedCode Try(string text, string name)
    {
        return Fix(text, LoopCounterIs("T-A", name));
    }

    /// <summary>
    /// The first variable of a for loop is renamed in its declaration, its condition, its incrementor and its body, a lambda in
    /// the body included; the second variable and a while loop are not touched.
    /// </summary>
    [Fact]
    public void TheCounterIsRenamedWhereverTheLoopUsesItALambdaIncluded()
    {
        var text = Lines("using System;", "", "class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int n = 0, m = 10; n < m; n++, m--)", "        {", "            Use(n);", "            Func<int> twice = () => n * 2;", "            Use(m + twice());", "        }", "", "        var k = 0;", "", "        while(k < 3)", "        {", "            k++;", "        }", "    }", "}");
        var expected = Lines("using System;", "", "class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int i = 0, m = 10; i < m; i++, m--)", "        {", "            Use(i);", "            Func<int> twice = () => i * 2;", "            Use(m + twice());", "        }", "", "        var k = 0;", "", "        while(k < 3)", "        {", "            k++;", "        }", "    }", "}");

        var fixedCode = Try(text, "i");

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 11 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// Two loops one after the other each get the name: the counter of one is not visible in the other.
    /// </summary>
    [Fact]
    public void TwoLoopsOneAfterTheOtherAreBothRenamed()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        for(var a = 0; a < 3; a++)", "        {", "        }", "", "        for(var b = 0; b < 3; b++)", "        {", "        }", "    }", "}");
        var expected = Lines("class A", "{", "    void M()", "    {", "        for(var i = 0; i < 3; i++)", "        {", "        }", "", "        for(var i = 0; i < 3; i++)", "        {", "        }", "    }", "}");

        var fixedCode = Try(text, "i");

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 9 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A loop inside a loop waits for the next pass, where the name given to the outer one is taken: the outer counter is renamed
    /// everywhere, its uses in the inner loop included, and the inner loop is left alone with the reason.
    /// </summary>
    [Fact]
    public void ALoopInsideALoopIsLeftAloneWhenTheOuterOneTookTheName()
    {
        var text = Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int i = 0; i < 3; i++)", "        {", "            for(int k = 0; k < i; k++)", "            {", "                Use(i + k);", "            }", "        }", "    }", "}");
        var expected = Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int j = 0; j < 3; j++)", "        {", "            for(int k = 0; k < j; k++)", "            {", "                Use(j + k);", "            }", "        }", "    }", "}");

        var fixedCode = Try(text, "j");

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 9 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(11, fixedCode.NotFixed[0].Line);
        Assert.Equal("`j` is already used here", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A rule that names two values gives the outer loop the first and the inner loop, in the next pass, the second.
    /// </summary>
    [Fact]
    public void ARuleThatNamesTwoValuesGivesTheInnerLoopTheSecond()
    {
        var text = Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int a = 0; a < 3; a++)", "        {", "            for(int b = 0; b < a; b++)", "            {", "                Use(a + b);", "            }", "        }", "    }", "}");
        var expected = Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for(int i = 0; i < 3; i++)", "        {", "            for(int j = 0; j < i; j++)", "            {", "                Use(i + j);", "            }", "        }", "    }", "}");

        var fixedCode = Fix(text, LoopCounterIsOneOf("T-A", "i", "j"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 9, 11 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A name a parameter, a field, a local of the loop or a local declared later in the block already has is taken: the counter
    /// is left alone with the reason, and the loop with a free name is written.
    /// </summary>
    [Fact]
    public void ANameTheLoopCanSeeOrDeclaresIsTakenAndTheCounterIsLeftAlone()
    {
        var text = Lines("class A", "{", "    private int i;", "", "    void Parameter(int p)", "    {", "        for(int n = 0; n < p; n++)", "        {", "        }", "    }", "", "    void Field()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "        }", "    }", "", "    void Inner()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            var i = n;", "        }", "    }", "}");

        var fixedCode = Fix(text, LoopCounterIs("T-A", "i"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(3, fixedCode.NotFixed.Count);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[0].Reason);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[1].Reason);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[2].Reason);
    }

    /// <summary>
    /// A parameter, a local declared later in the same block and a local function of the block take the name too.
    /// </summary>
    [Fact]
    public void AParameterALaterLocalAndALocalFunctionTakeTheName()
    {
        var text = Lines("class A", "{", "    void Parameter(int i)", "    {", "        for(int n = 0; n < 3; n++)", "        {", "        }", "    }", "", "    void Later()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "        }", "", "        var i = 1;", "    }", "", "    void Function()", "    {", "        int i()", "        {", "            return 1;", "        }", "", "        for(int n = 0; n < 3; n++)", "        {", "        }", "    }", "}");

        var fixedCode = Fix(text, LoopCounterIs("T-A", "i"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal(3, fixedCode.NotFixed.Count);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[0].Reason);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[1].Reason);
        Assert.Equal("`i` is already used here", fixedCode.NotFixed[2].Reason);
    }

    /// <summary>
    /// A counter named inside nameof is left alone, because the text the program gets would change.
    /// </summary>
    [Fact]
    public void ACounterNamedInsideNameofIsLeftAlone()
    {
        var text = Lines("class A", "{", "    void Use(string value)", "    {", "    }", "", "    void M()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            Use(nameof(n));", "        }", "    }", "}");

        var fixedCode = Try(text, "i");

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(9, fixedCode.NotFixed[0].Line);
        Assert.Equal("the counter is named inside nameof", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A loop that is not a for loop, a for loop that declares nothing and a for loop that sets an outer variable have no counter.
    /// </summary>
    [Fact]
    public void ALoopThatDeclaresNoCounterIsLeftAlone()
    {
        var text = Lines("class A", "{", "    void M(int[] items)", "    {", "        var x = 0;", "", "        foreach(var item in items)", "        {", "        }", "", "        for(;;)", "        {", "            break;", "        }", "", "        for(x = 0; x < 3; x++)", "        {", "        }", "    }", "}");
        var rule = Requiring("T-A", "loop", NoConditions, Conditions(Condition("counter", Comparison.Is, Text("i"))));

        var fixedCode = Fix(text, rule);

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal(3, fixedCode.NotFixed.Count);
        Assert.Equal("the loop is not a for loop that declares a variable", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the loop is not a for loop that declares a variable", fixedCode.NotFixed[1].Reason);
        Assert.Equal("the loop is not a for loop that declares a variable", fixedCode.NotFixed[2].Reason);
    }

    /// <summary>
    /// A name spelled like the counter that binds to nothing might be one more use, so the counter is left alone.
    /// </summary>
    [Fact]
    public void AUseThatDoesNotResolveLeavesTheCounterAlone()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            n item = null;", "        }", "    }", "}");

        var fixedCode = Try(text, "i");

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a use of the counter does not resolve", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A counter whose name is part of what the program gets or shows is left alone: the member an anonymous type is given, the
    /// element a tuple is given, the text a parameter keeps of its argument and the text an expression tree shows.
    /// </summary>
    [Fact]
    public void ACounterWhoseNameIsPartOfWhatTheProgramGetsIsLeftAlone()
    {
        var text = Lines("using System;", "using System.Linq.Expressions;", "using System.Runtime.CompilerServices;", "", "class A", "{", "    void Check(int value, [CallerArgumentExpression(\"value\")] string text = null)", "    {", "    }", "", "    void Anonymous()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            var t = new { n };", "        }", "    }", "", "    void Tuple()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            var t = (n, 1);", "        }", "    }", "", "    void Text()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            Check(n);", "        }", "    }", "", "    void Tree()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "            Expression<Func<int>> e = () => n;", "        }", "    }", "}");

        var fixedCode = Try(text, "i");

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(4, fixedCode.NotFixed.Count);
        Assert.Equal("the counter gives its name to a member of an anonymous type or to an element of a tuple", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the counter gives its name to a member of an anonymous type or to an element of a tuple", fixedCode.NotFixed[1].Reason);
        Assert.Equal("the counter is passed where the text of the argument is kept", fixedCode.NotFixed[2].Reason);
        Assert.Equal("the counter is used inside an expression tree", fixedCode.NotFixed[3].Reason);
    }

    /// <summary>
    /// A name that is a keyword or not a name at all is never written.
    /// </summary>
    [Fact]
    public void AValueThatIsNotANameACounterCanHaveIsNeverWritten()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "        for(int n = 0; n < 3; n++)", "        {", "        }", "    }", "}");

        Assert.Equal(text, Try(text, "int").Text);
        Assert.Equal(text, Try(text, "1x").Text);
        Assert.Equal(text, Try(text, "var").Text);
    }

    /// <summary>
    /// A file with carriage returns and tabs keeps every other byte.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsAndTabsKeepsEveryOtherByte()
    {
        var text = WithCrLf(WithTabs(Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for (int n = 0;", "             n < 3;", "             n++)", "        {", "            Use(n);", "        }", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("class A", "{", "    void Use(int value)", "    {", "    }", "", "    void M()", "    {", "        for (int i = 0;", "             i < 3;", "             i++)", "        {", "            Use(i);", "        }", "    }", "}")));

        var fixedCode = Try(text, "i");

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// The counter is left alone where a receiver, an element of a collection initializer or an index is passed to the parameter
    /// whose text the call keeps. It is renamed in a plain call, and wherever it is passed to another parameter than the one whose
    /// text is kept.
    /// </summary>
    [Fact]
    public void AReceiverCollectionElementAndIndexWhoseTextIsKeptAreLeftAlone()
    {
        var declarations = Lines(
            "using System.Collections;",
            "using System.Runtime.CompilerServices;",
            "static class Extensions",
            "{",
            "    public static void Check(this int value, [CallerArgumentExpression(\"value\")] string text = null) { }",
            "    public static void CheckOther(this int value, int other, [CallerArgumentExpression(\"other\")] string text = null) { }",
            "}",
            "class Bag : IEnumerable",
            "{",
            "    public void Add(int value, [CallerArgumentExpression(\"value\")] string text = null) { }",
            "    public void Add(int value, int other, [CallerArgumentExpression(\"other\")] string text = null) { }",
            "    public IEnumerator GetEnumerator() { return null; }",
            "}",
            "class Box",
            "{",
            "    public string this[int value, [CallerArgumentExpression(\"value\")] string text = null] { get { return text; } }",
            "    public string this[int other, int value, [CallerArgumentExpression(\"other\")] string text = null] { get { return text; } }",
            "}",
            "class A",
            "{",
            "    private void Use(int value) { }",
            "    private void CheckOther(int value, int other, [CallerArgumentExpression(\"other\")] string text = null) { }",
            "    private void M(Box box)",
            "    {");
        var kept = Lines(
            "        for(var idx = 0; idx < 3; idx++) { idx.Check(); }",
            "        for(var idx = 0; idx < 3; idx++) { var bag = new Bag { idx }; }",
            "        for(var idx = 0; idx < 3; idx++) { var name = box[idx]; }");
        var renamed = Lines(
            "        for(var idx = 0; idx < 3; idx++) { CheckOther(idx, 0); }",
            "        for(var idx = 0; idx < 3; idx++)",
            "        {",
            "            Use(idx);",
            "            idx.CheckOther(0);",
            "            var bag = new Bag { { idx, 0 } };",
            "            var name = box[value: idx, other: 0];",
            "        }",
            "    }",
            "}");
        var expected = declarations + kept + Lines(
            "        for(var i = 0; i < 3; i++) { CheckOther(i, 0); }",
            "        for(var i = 0; i < 3; i++)",
            "        {",
            "            Use(i);",
            "            i.CheckOther(0);",
            "            var bag = new Bag { { i, 0 } };",
            "            var name = box[value: i, other: 0];",
            "        }",
            "    }",
            "}");

        var fixedCode = Try(declarations + kept + renamed, "i");

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 28, 29 }, fixedCode.Fixed);
        Assert.Equal(3, fixedCode.NotFixed.Count);
        Assert.Equal(25, fixedCode.NotFixed[0].Line);
        Assert.Equal(26, fixedCode.NotFixed[1].Line);
        Assert.Equal(27, fixedCode.NotFixed[2].Line);
        Assert.All(fixedCode.NotFixed, AssertCounterTextIsKept);
        Assert.Empty(fixedCode.Changes);
    }

    private static void AssertCounterTextIsKept(PlaceNotFixed place)
    {
        Assert.Equal("the counter is passed where the text of the argument is kept", place.Reason);
    }
}