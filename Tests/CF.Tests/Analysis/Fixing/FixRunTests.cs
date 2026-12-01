using System;
using CF.Analysis;
using CF.Core.Fixes;
using CF.Core.Rules;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// One run of a fix on a text: what is found, what is changed, what is left alone and why.
/// </summary>
public sealed class FixRunTests
{
    /// <summary>
    /// A rule that requires no empty line after an early return: the empty line goes.
    /// </summary>
    [Fact]
    public void ARuleThatRequiresNoEmptyLineAfterAnEarlyReturnTakesTheEmptyLineAway()
    {
        var where = Conditions(Condition("follows", Comparison.Is, Text("early-exit")));
        var rule = Requiring("T-A", "statement", where, Conditions(Condition("blankLineBefore", Comparison.Is, Flag(false))));
        var text = InMethod("        if (x == 0)", "            return 0;", string.Empty, "        return x;");
        var expected = InMethod("        if (x == 0)", "            return 0;", "        return x;");

        var fixedCode = Fix(text, rule);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 8 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A rule that forbids braces round one statement: the word it can change is the braces, and the count of statements has no writer.
    /// </summary>
    [Fact]
    public void ARuleThatForbidsBracesRoundOneStatementChangesTheBraces()
    {
        var where = Conditions(Condition("statementsInBody", Comparison.Is, Number(1)), Condition("braces", Comparison.Is, Flag(true)));
        var rule = Forbidding("T-A", "if-statement", where);
        var text = InMethod("        if (a) { F(); }", "        if (b) { F(); G(); }");
        var expected = InMethod("        if (a) F();", "        if (b) { F(); G(); }");

        var fixedCode = Fix(text, rule);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A word that has no writer cannot be changed, and the text comes back as it was with the word named.
    /// </summary>
    [Fact]
    public void AWordWithNoWriterGivesNoFix()
    {
        var rule = Requiring("T-A", "method", NoConditions, Conditions(Condition("parameterCount", Comparison.AtMost, Number(3))));
        var text = Lines("class A", "{", "    void M(int a, int b, int c, int d, int e)", "    {", "    }", "}");

        var fixedCode = Fix(text, rule);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(3, fixedCode.NotFixed[0].Line);
        Assert.Equal("`parameterCount` cannot be changed automatically", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A place that is fixed and a place that is not, in one text: each list says its part and the text has only the fix.
    /// </summary>
    [Fact]
    public void APlaceFixedAndAPlaceNotFixedEachSayTheirPart()
    {
        var text = InMethod("        if (a) { F(); }", "        if (b) { var y = 1; }");
        var expected = InMethod("        if (a) F();", "        if (b) { var y = 1; }");

        var fixedCode = Fix(text, IfBraces("T-A", false));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(6, fixedCode.NotFixed[0].Line);
        Assert.Equal(9, fixedCode.NotFixed[0].Column);
        Assert.Equal("the braces cannot be taken away here: a declaration cannot be the body without braces", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A statement on its own is read as a fragment of code and fixed in the same way.
    /// </summary>
    [Fact]
    public void AFragmentThatIsAStatementAloneIsFixed()
    {
        var fixedCode = CodeAnalyzer.FixFragment("if (a) F();", IfBraces("T-A", true));

        Assert.Equal("if (a)\n{\n    F();\n}", fixedCode.Text);
        Assert.Equal(new int[] { 1 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A fragment that is statements in a block, with an empty line to add, is fixed too.
    /// </summary>
    [Fact]
    public void AFragmentOfAFileIsFixedLikeAFile()
    {
        var fixedCode = CodeAnalyzer.FixFragment(InMethod("        var y = 1;", "        return y;"), BlankLine("T-A", "return", true));

        Assert.Equal(InMethod("        var y = 1;", string.Empty, "        return y;"), fixedCode.Text);
    }

    /// <summary>
    /// Code switched by a symbol is not fixed: the first #if is named and the text comes back as it was.
    /// </summary>
    [Fact]
    public void ACodeSwitchedByASymbolIsNotFixed()
    {
        var text = Lines("class A", "{", "    void M(bool a)", "    {", "#if DEBUG", "        F();", "#endif", "        if (a)", "            G();", "    }", "}");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal(1, fixedCode.NotFixed[0].Column);
        Assert.Equal("the file has code switched by a symbol", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A text that does not parse is not fixed, and no message of the compiler is shown.
    /// </summary>
    [Fact]
    public void ATextThatDoesNotParseIsNotFixed()
    {
        var text = Lines("class A", "{", "    void M(bool a)", "    {", "        if (a)", "            G(;", "    }", "}");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("the file does not parse", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A place right after a directive is left alone, whichever way the empty line would go.
    /// </summary>
    [Fact]
    public void APlaceBesideADirectiveIsLeftAlone()
    {
        var text = Lines("class A", "{", "    int M(int x)", "    {", "        var y = x;", "#region Result", "        return y;", "#endregion", "    }", "}");

        var adding = Fix(text, BlankLine("T-A", "return", true));
        var taking = Fix(text.Replace("        var y = x;\n", "        var y = x;\n\n"), BlankLine("T-A", "return", false));

        Assert.Equal(text, adding.Text);
        Assert.Equal("the place is beside a directive", adding.NotFixed[0].Reason);
        Assert.Equal("the place is beside a directive", taking.NotFixed[0].Reason);
    }

    /// <summary>
    /// A line the caller leaves alone is skipped without a word: it is neither fixed nor reported.
    /// </summary>
    [Fact]
    public void ALineTheCallerLeavesAloneIsSkippedSilently()
    {
        var text = InMethod("        if (a)", "            F();", "        if (b)", "            G();");
        var code = new CodeToFix { Path = SamplePath, Text = text, LinesToLeaveAlone = new int[] { 5 } };
        var expected = InMethod("        if (a)", "            F();", "        if (b)", "        {", "            G();", "        }");

        var fixedCode = CodeAnalyzer.FixFile(code, IfBraces("T-A", true));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 7 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A line the caller leaves alone stays alone when it is the only place: nothing changes and nothing is said.
    /// </summary>
    [Fact]
    public void ATextWhoseOnlyPlaceIsLeftAloneComesBackWithNothingSaid()
    {
        var text = InMethod("        if (a)", "            F();");
        var code = new CodeToFix { Path = SamplePath, Text = text, LinesToLeaveAlone = new int[] { 5 } };

        var fixedCode = CodeAnalyzer.FixFile(code, IfBraces("T-A", true));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A rule of another language has nothing to fix.
    /// </summary>
    [Fact]
    public void ARuleOfAnotherLanguageHasNothingToFix()
    {
        var other = Requiring("T-A", "if-statement", NoConditions, Conditions(Condition("braces", Comparison.Is, Flag(true))));
        var rule = new RuleDefinition { Id = other.Id, Language = "python", ArtifactType = other.ArtifactType, Title = other.Title, Where = other.Where, Require = other.Require, Paths = Array.Empty<string>() };
        var text = InMethod("        if (a)", "            F();");

        var fixedCode = Fix(text, rule);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A rule that asks the opposite of the rule being fixed, given as an active rule, stops the fix and is named.
    /// </summary>
    [Fact]
    public void ARuleThatAsksTheOppositeStopsTheFixAndIsNamed()
    {
        var text = InMethod("        if (a)", "            F();");
        var code = new CodeToFix { Path = SamplePath, Text = text, ActiveRules = new RuleDefinition[] { IfBraces("T-B", false) } };

        var fixedCode = CodeAnalyzer.FixFile(code, IfBraces("T-A", true));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(5, fixedCode.NotFixed[0].Line);
        Assert.Equal("it would break the rule \"The rule T-B\"", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The rule being fixed, among the active rules, is not another rule: it does not stop its own fix.
    /// </summary>
    [Fact]
    public void TheRuleBeingFixedAmongTheActiveRulesDoesNotStopItsOwnFix()
    {
        var rule = IfBraces("T-A", true);
        var text = InMethod("        if (a)", "            F();");
        var code = new CodeToFix { Path = SamplePath, Text = text, ActiveRules = new RuleDefinition[] { rule } };

        var fixedCode = CodeAnalyzer.FixFile(code, rule);

        Assert.NotEqual(text, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
    }

    /// <summary>
    /// A place that waits for a pass beyond the fifth stays as it was, with the reason said, and the others are fixed.
    /// </summary>
    [Fact]
    public void APlaceNotDoneAfterTheLastPassIsReportedWithItsReason()
    {
        var text = InMethod("        if (a)", "            if (b)", "                if (c)", "                    if (x > 1)", "                        if (x > 2)", "                            if (x > 3)", "                                if (x > 4)", "                                    F();");

        var fixedCode = Fix(text, IfBraces("T-A", true));

        Assert.Equal(new int[] { 5, 6, 7, 8, 9 }, fixedCode.Fixed);
        Assert.Equal(2, fixedCode.NotFixed.Count);
        Assert.Equal(10, fixedCode.NotFixed[0].Line);
        Assert.Equal(11, fixedCode.NotFixed[1].Line);
        Assert.Equal("the fix stopped after five passes before this place was done", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the fix stopped after five passes before this place was done", fixedCode.NotFixed[1].Reason);
    }

    /// <summary>
    /// The sentence a writer gives for a write that changes what the program does is handed back; the same sentence from three
    /// places is handed back once.
    /// </summary>
    [Fact]
    public void TheSameSentenceOfThreePlacesIsHandedBackOnce()
    {
        var text = InMethod("        var y = x + 1;", "        return y;", "        return x;", "        return 0;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new SentenceWriter()));

        Assert.Equal(3, fixedCode.Fixed.Count);
        Assert.Equal(new string[] { "adds an empty line, which the program does not notice" }, fixedCode.Changes);
    }

    /// <summary>
    /// Sentences that differ, because each names its place, all stay, in the order the places come.
    /// </summary>
    [Fact]
    public void SentencesThatDifferAreAllHandedBackInOrder()
    {
        var text = InMethod("        var y = x + 1;", "        return y;", "        return x;");

        var fixedCode = Fix(FileOf(text), BlankLine("T-A", "return", true), Catalog(new NumberedSentenceWriter()));

        Assert.Equal(2, fixedCode.Fixed.Count);
        Assert.Equal(new string[] { "adds an empty line before line 6", "adds an empty line before line 7" }, fixedCode.Changes);
    }
}