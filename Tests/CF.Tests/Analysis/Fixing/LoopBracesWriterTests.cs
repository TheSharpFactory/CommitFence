using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The writer of the braces of a loop body, in both directions, on the text the fix is given.
/// </summary>
public sealed class LoopBracesWriterTests
{
    /// <summary>
    /// The body of a while, a foreach and a for is wrapped, each laid out as the place is.
    /// </summary>
    [Fact]
    public void TheBodyOfEveryKindOfLoopIsWrapped()
    {
        var text = InMethod("        while (a)", "            F();", "        foreach (var item in b) G(item);", "        for (var i = 0; i < x; i++)", "            H(i);");
        var expected = InMethod("        while (a)", "        {", "            F();", "        }", "        foreach (var item in b)", "        {", "            G(item);", "        }", "        for (var i = 0; i < x; i++)", "        {", "            H(i);", "        }");

        var fixedCode = Fix(text, LoopBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 7, 8 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A do loop is wrapped with the while kept on its own line after the closing brace.
    /// </summary>
    [Fact]
    public void ADoLoopKeepsItsWhileAfterTheClosingBrace()
    {
        var text = InMethod("        do F(); while (a);");
        var expected = InMethod("        do", "        {", "            F();", "        }", "        while (a);");

        var fixedCode = Fix(text, LoopBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// The braces of a loop body of one statement are taken away, in each of the layouts.
    /// </summary>
    [Fact]
    public void TheBracesOfALoopBodyOfOneStatementAreTakenAway()
    {
        var text = InMethod("        while (a)", "        {", "            F();", "        }", "        foreach (var item in b) { G(item); }");
        var expected = InMethod("        while (a)", "            F();", "        foreach (var item in b) G(item);");

        var fixedCode = Fix(text, LoopBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
    }

    /// <summary>
    /// A loop that ends the body of an if with an else keeps its braces when taking them away would give the else to the if inside.
    /// </summary>
    [Fact]
    public void ALoopAtTheEndOfAnIfBodyKeepsItsBracesWhenTheElseWouldChangeOwner()
    {
        var text = InMethod("        if (a) while (b) { if (c) F(); } else G();");

        var fixedCode = Fix(text, LoopBraces("T-A", false));

        Assert.Equal(text, fixedCode.Text);
        Assert.Equal("the braces cannot be taken away here: an else that follows would belong to the if inside", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>Taking braces off an inline do loop keeps its tokens and the existing space before while, if any.</summary>
    /// <param name="statement">The original do loop.</param>
    /// <param name="expectedStatement">The do loop without braces.</param>
    [Theory]
    [InlineData("do {F();} while(a);", "do F(); while(a);")]
    [InlineData("do{F();}while(a);", "do F();while(a);")]
    public void RemovingBracesKeepsTheDoLoopTokensSeparate(string statement, string expectedStatement)
    {
        var text = InMethod("        " + statement);
        var expected = InMethod("        " + expectedStatement);

        var fixedCode = Fix(text, LoopBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Single(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }
}