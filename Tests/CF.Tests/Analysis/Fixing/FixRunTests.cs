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

    private static RuleDefinition ForbidThisAccessAndNullComparison()
    {
        var where = Conditions(Condition("kind", Comparison.IsOneOf, Text("this-access"), Text("null-comparison")));

        return Forbidding("T-A", "construct", where);
    }

    /// <summary>
    /// Two constructs that start at the same place are two places: where the this goes and the comparison cannot be written
    /// without its construct, the comparison stays with its own reason, at its own column of the original text.
    /// </summary>
    [Fact]
    public void TwoConstructsAtOneStartAreTwoPlacesWhenOnlyTheFirstCanBeFixed()
    {
        var text = Lines("class A", "{", "    object Obj;", "    bool M()", "    {", "        return this.Obj == null;", "    }", "}");
        var expected = Lines("class A", "{", "    object Obj;", "    bool M()", "    {", "        return Obj == null;", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccessAndNullComparison());

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 6 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(6, fixedCode.NotFixed[0].Line);
        Assert.Equal(16, fixedCode.NotFixed[0].Column);
        Assert.Equal("the compared value is not a nullable value type", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The same two constructs where only the comparison can be fixed: the comparison is fixed, and the this stays with its own
    /// reason instead of losing it to the other place.
    /// </summary>
    [Fact]
    public void TwoConstructsAtOneStartAreTwoPlacesWhenOnlyTheSecondCanBeFixed()
    {
        var text = Lines("class A", "{", "    int? x;", "    bool M(int? x)", "    {", "        return this.x == null;", "    }", "}");
        var expected = Lines("class A", "{", "    int? x;", "    bool M(int? x)", "    {", "        return !this.x.HasValue;", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccessAndNullComparison());

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 6 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(6, fixedCode.NotFixed[0].Line);
        Assert.Equal(16, fixedCode.NotFixed[0].Column);
        Assert.Equal("`x` alone would mean the parameter, not the member", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The same two constructs where both can be fixed: both are fixed and both are counted.
    /// </summary>
    [Fact]
    public void TwoConstructsAtOneStartAreTwoPlacesWhenBothCanBeFixed()
    {
        var text = Lines("class A", "{", "    int? Value;", "    bool M()", "    {", "        return this.Value == null;", "    }", "}");
        var expected = Lines("class A", "{", "    int? Value;", "    bool M()", "    {", "        return !Value.HasValue;", "    }", "}");

        var fixedCode = Fix(text, ForbidThisAccessAndNullComparison());

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 6, 6 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A fix that leaves another active rule with the same number of places, but one of them new, is not given back for the
    /// place that made it: the first place is fixed and the second is left alone, with the other rule named.
    /// </summary>
    [Fact]
    public void AFixThatGivesAnotherActiveRuleANewPlaceIsLeftAloneForThatPlace()
    {
        var text = Lines("using System;", string.Empty, "class A", "{", "    Int32 a;", "    String b;", "}");
        var expected = Lines("using System;", string.Empty, "class A", "{", "    int a;", "    String b;", "}");
        var other = Forbidding("T-OTHER", "usage", Conditions(Condition("writtenName", Comparison.IsOneOf, Text("Int32"), Text("string"))));
        var code = new CodeToFix { Path = SamplePath, Text = text, ActiveRules = new RuleDefinition[] { other } };

        var fixedCode = CodeAnalyzer.FixFile(code, NameRules.ForbidNetNames("T-FIX"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(6, fixedCode.NotFixed[0].Line);
        Assert.Equal("it would break the rule \"The rule T-OTHER\"", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A fix reads the code with the global usings of the file's project: Int32 with no using of its own resolves through them
    /// and is fixed; with no project it does not resolve, and nothing is fixed.
    /// </summary>
    [Fact]
    public void AFixReadsTheCodeWithTheUsingsOfTheProject()
    {
        var text = Lines("class A", "{", "    Int32 a;", "}");
        var project = new ProjectContext("/work", null, new string[] { "global using global::System;" }, null);
        var code = new CodeToFix { Path = SamplePath, Text = text, Project = project };

        var withUsings = CodeAnalyzer.FixFile(code, NameRules.ForbidNetNames("T-FIX"));
        var without = CodeAnalyzer.FixFile(FileOf(text), NameRules.ForbidNetNames("T-FIX"));

        Assert.Equal(Lines("class A", "{", "    int a;", "}"), withUsings.Text);
        Assert.Equal(new int[] { 3 }, withUsings.Fixed);
        Assert.Equal(text, without.Text);
        Assert.Empty(without.Fixed);
    }

    /// <summary>
    /// A fix that turns one place of another active rule into two is not given back: the declaration of two private fields split
    /// in two leaves the rule against private fields with two places where it had one.
    /// </summary>
    [Fact]
    public void AFixThatTurnsOnePlaceOfAnotherActiveRuleIntoTwoIsLeftAlone()
    {
        var text = Lines("class A", "{", "    private int a, b;", "}");
        var other = Forbidding("T-OTHER", "field", Conditions(Condition("writtenAccess", Comparison.Is, Text("private"))));
        var code = new CodeToFix { Path = SamplePath, Text = text, ActiveRules = new RuleDefinition[] { other } };

        var fixedCode = CodeAnalyzer.FixFile(code, Requiring("T-FIX", "field", NoConditions, Conditions(Condition("variables", Comparison.Is, Number(1)))));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(3, fixedCode.NotFixed[0].Line);
        Assert.Equal("it would break the rule \"The rule T-OTHER\"", fixedCode.NotFixed[0].Reason);
    }
}