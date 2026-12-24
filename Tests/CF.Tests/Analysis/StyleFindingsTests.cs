using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// A style finding brings the lines that decided it, so a review names them without listing the repository's rules.
/// </summary>
public sealed class StyleFindingsTests
{
    private static string Root { get; } = "/repo";
    private static string Option { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string ListedId { get; } = "CA1822";
    private static string Code { get; } = "class A\n{\n    void M()\n    {\n        M();\n\n\n        M();\n    }\n}\n";

    /// <summary>A .editorconfig chain whose preference and severity come from two lines; see <see cref="Expand" />.</summary>
    private static string BaseConfig { get; } = "[*.cs] P # [*.cs] S #";

    private int _listings;

    private static SyntaxTree Parse()
    {
        return CSharpSyntaxTree.ParseText(Code, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The root file sets the severity given; the folder below sets error for B.cs alone. The finding is reported under
    /// the path in the repository, as a review reports it.
    /// </summary>
    private static Finding FindingIn(string path, string severity)
    {
        var root = "[*.cs]\n" + Option + " = false:silent\ndotnet_diagnostic.IDE2000.severity = " + severity + "\n";

        return FindingUnder(path, root, "[B.cs]\ndotnet_diagnostic.IDE2000.severity = error\n");
    }

    /// <summary>The one finding of a file under a root .editorconfig and one in the folder below it.</summary>
    private static Finding FindingUnder(string path, string root, string child)
    {
        var configs = new ProjectFileText[]
        {
            new ProjectFileText(Root + "/.editorconfig", root),
            new ProjectFileText(Root + "/child/.editorconfig", child)
        };
        var source = Root + "/" + path;
        var option = new EditorConfigStyle(configs).MultipleBlankLinesFor(source);

        var finding = Assert.Single(StyleFindings.ForFile(Parse(), source, Root, option));

        return finding.InFile(path);
    }

    private static Finding[] ListedFindings()
    {
        return new Finding[]
        {
            new Finding { RuleId = ListedId, Source = FindingSource.EditorConfig, File = "A.cs", Line = 1, FileSeverity = "warning" },
            new Finding { RuleId = ListedId, Source = FindingSource.EditorConfig, File = "C.cs", Line = 1, FileSeverity = "warning" }
        };
    }

    private IReadOnlyList<FileRule> ListRules()
    {
        _listings++;

        var request = new CSharpFileRuleRequest
        {
            Id = ListedId,
            Title = "Mark members as static",
            Setting = "warning",
            State = FileRuleState.On,
            Severity = Severity.Warn,
            File = ".editorconfig",
            Line = 4
        };

        return new FileRule[] { FileRule.ForCSharp(request) };
    }

    private static string Describe(FileRuleOrigin origin)
    {
        return origin.File + ":" + origin.Line + " [" + origin.Section + "] " + origin.Key + "=" + origin.Value;
    }

    private static string Shown(FileRule rule, string path)
    {
        var place = rule.ForPath(path);
        var shown = place.Effect + " for " + rule.Scope(place) + ", " + rule.File + " line " + place.Line;

        foreach(var line in place.Lines)
        {
            shown += "; " + line.Number + " " + line.Text;
        }

        return shown;
    }

    /// <summary>
    /// One ID, two files, two settings: each finding names its own lines, the first block and warning included.
    /// </summary>
    [Fact]
    public void EachFileKeepsTheLinesThatDecidedItsOwnFinding()
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[] { FindingIn("A.cs", "warning") });
        run.AddFindings(new Finding[] { FindingIn("child/B.cs", "warning") });
        run.ApplyPolicies(Strictness.Standard, readFileRules: ListRules);
        var result = run.ToResult(TimeSpan.Zero);

        Assert.Equal(0, _listings);
        Assert.Empty(StyleFindings.ForFile(Parse(), Root + "/A.cs", Root, null));

        var outer = result.Findings[0];
        var inner = result.Findings[1];
        var outerRule = result.RuleOf(outer).File;
        var innerRule = result.RuleOf(inner).File;

        Assert.Equal("A.cs IDE2000 6:1 Warn warning csharp", outer.File + " " + outer.RuleId + " " + outer.Line + ":" + outer.Column + " " + outer.Severity + " " + outer.FileSeverity + " " + outer.Language);
        Assert.Equal(Severity.Block, inner.Severity);
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(outerRule.Preference));
        Assert.Equal(".editorconfig:3 [*.cs] dotnet_diagnostic.IDE2000.severity=warning", Describe(outerRule.SeveritySource));
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(innerRule.Preference));
        Assert.Equal("child/.editorconfig:2 [B.cs] dotnet_diagnostic.IDE2000.severity=error", Describe(innerRule.SeveritySource));
        Assert.Equal("Warns for *.cs, .editorconfig line 3; 2 " + Option + " = false:silent; 3 dotnet_diagnostic.IDE2000.severity = warning", Shown(outerRule, "A.cs"));
        Assert.Equal("Blocks for B.cs, child/.editorconfig line 2; 2 dotnet_diagnostic.IDE2000.severity = error", Shown(innerRule, "child/B.cs"));
        Assert.Null(innerRule.ForPath("A.cs"));
    }

    /// <summary>
    /// The finding and the rule shown beside it get the same effect from the file's word.
    /// </summary>
    /// <param name="preset">The strictness of the review.</param>
    /// <param name="word">The severity the file sets.</param>
    /// <param name="expected">The effect on the finding.</param>
    /// <param name="shown">The effect the rule shows.</param>
    [Theory]
    [InlineData(StrictnessPreset.Strict, "warning", Severity.Block, "Blocks")]
    [InlineData(StrictnessPreset.Strict, "suggestion", Severity.Warn, "Warns")]
    public void StrictnessIsAppliedOnceToTheFindingAndItsRule(StrictnessPreset preset, string word, Severity expected, string shown)
    {
        var run = new ReviewRun();

        run.AddFindings(new Finding[] { FindingIn("A.cs", word) });
        run.ApplyPolicies(Strictness.For(preset));
        var result = run.ToResult(TimeSpan.Zero);

        var finding = Assert.Single(result.Findings);
        var rule = result.RuleOf(finding).File;

        Assert.Equal(expected, finding.Severity);
        Assert.Equal(expected, rule.Severity);
        Assert.Equal(shown, rule.Main.Effect);
        Assert.Equal(word, rule.Setting);
    }

    /// <summary>
    /// A finding with its own rule and findings without one, in either order: one listing, and each gets its own.
    /// </summary>
    /// <param name="listedFirst">Whether the findings that need the listing come first.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MixedFindingsListTheRepositoryRulesOnce(bool listedFirst)
    {
        var run = new ReviewRun();
        var resolved = new Finding[] { FindingIn("A.cs", "warning") };

        if(listedFirst)
        {
            run.AddFindings(ListedFindings());
            run.AddFindings(resolved);
        }
        else
        {
            run.AddFindings(resolved);
            run.AddFindings(ListedFindings());
        }

        run.ApplyPolicies(Strictness.Standard, readFileRules: ListRules);
        var result = run.ToResult(TimeSpan.Zero);

        Assert.Equal(1, _listings);
        Assert.Equal(3, result.Findings.Count);

        foreach(var finding in result.Findings)
        {
            var rule = result.RuleOf(finding).File;

            Assert.Equal(finding.RuleId, rule.Id);
            Assert.Equal(string.CompareOrdinal(finding.RuleId, ListedId) != 0, rule.SeveritySource != null);
        }
    }

    /// <summary>
    /// Two trees report the same finding, and one line behind the preference or the severity differs: both stay, each
    /// with its own lines and tree.
    /// </summary>
    /// <param name="root">The second tree's root .editorconfig, in the words of <see cref="Expand" />.</param>
    /// <param name="child">The second tree's .editorconfig in the folder below.</param>
    [Theory]
    [InlineData("[*.cs] # # [*.cs] S #", "[*.cs] P")]
    [InlineData("[*] P # [*.cs] S #", "")]
    [InlineData("[*.cs] # P [*.cs] S #", "")]
    [InlineData("[*.cs] Q # [*.cs] S #", "")]
    [InlineData("[*.cs] P # [*.cs] # #", "[*.cs] # # # S")]
    [InlineData("[*.cs] P # [*] S #", "")]
    [InlineData("[*.cs] P # [*.cs] # S", "")]
    [InlineData("[*.cs] P # [*.cs] T #", "")]
    public void ADifferentOriginKeepsTheFindingsOfTwoTreesApart(string root, string child)
    {
        var first = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);
        var second = FindingUnder("child/A.cs", Expand(root), Expand(child));
        var samePreference = string.CompareOrdinal(Describe(first.ResolvedFileRule.Preference), Describe(second.ResolvedFileRule.Preference)) == 0;
        var sameSeverity = string.CompareOrdinal(Describe(first.ResolvedFileRule.SeveritySource), Describe(second.ResolvedFileRule.SeveritySource)) == 0;

        var result = ReviewTwoTrees(first, Strictness.Standard, second, Strictness.Standard);

        Assert.NotEqual(samePreference, sameSeverity);
        Assert.Equal(2, result.Findings.Count);
        AssertFrom(result, result.Findings[0], first, "first");
        AssertFrom(result, result.Findings[1], second, "second");
    }

    /// <summary>
    /// Two trees whose files say the same, parsed apart, report one finding for both, under the stronger effect.
    /// </summary>
    /// <param name="first">The strictness of the first tree's review.</param>
    /// <param name="second">The strictness of the second.</param>
    /// <param name="expected">The effect of the one finding.</param>
    /// <param name="reported">The tree the finding is reported from.</param>
    [Theory]
    [InlineData(StrictnessPreset.Standard, StrictnessPreset.Standard, Severity.Warn, "first")]
    [InlineData(StrictnessPreset.Standard, StrictnessPreset.Strict, Severity.Block, "second")]
    [InlineData(StrictnessPreset.Strict, StrictnessPreset.Standard, Severity.Block, "first")]
    public void TheSameOriginsMergeTheFindingsOfTwoTrees(StrictnessPreset first, StrictnessPreset second, Severity expected, string reported)
    {
        var one = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);
        var other = FindingUnder("child/A.cs", Expand(BaseConfig), string.Empty);

        var result = ReviewTwoTrees(one, Strictness.For(first), other, Strictness.For(second));

        var finding = Assert.Single(result.Findings);
        var rule = result.RuleOf(finding).File;

        Assert.Equal(expected, finding.Severity);
        Assert.Equal(expected, rule.Severity);
        Assert.Equal(".editorconfig:2 [*.cs] " + Option + "=false:silent", Describe(rule.Preference));
        Assert.Equal(".editorconfig:5 [*.cs] dotnet_diagnostic.IDE2000.severity=warning", Describe(rule.SeveritySource));
        Assert.Equal(reported, result.ReportedTrees[finding]);
        Assert.Equal(new string[] { "first", "second" }, result.FindingTrees[finding]);
    }

    private static void AssertFrom(ReviewResult result, Finding finding, Finding source, string tree)
    {
        var rule = result.RuleOf(finding).File;

        Assert.Equal(Describe(source.ResolvedFileRule.Preference), Describe(rule.Preference));
        Assert.Equal(Describe(source.ResolvedFileRule.SeveritySource), Describe(rule.SeveritySource));
        Assert.Equal(tree, result.ReportedTrees[finding]);
        Assert.Equal(new string[] { tree }, result.FindingTrees[finding]);
    }

    /// <summary>Reviews one finding of the same place in each of two trees, as a push of two refs does.</summary>
    private static ReviewResult ReviewTwoTrees(Finding first, Strictness firstStrictness, Finding second, Strictness secondStrictness)
    {
        var run = new ReviewRun { Tree = "first" };

        run.AddFindings(new Finding[] { first });
        run.ApplyPolicies(firstStrictness);

        run.Tree = "second";
        run.AddFindings(new Finding[] { second });
        run.ApplyPolicies(secondStrictness);

        return run.ToResult(TimeSpan.Zero);
    }

    /// <summary>
    /// Writes a file from short words: P and Q are two values of the preference, S and T two keys of the severity,
    /// "#" is a comment line and a section header stands for itself.
    /// </summary>
    private static string Expand(string words)
    {
        var text = string.Empty;
        var remaining = words.AsSpan();

        foreach(var range in remaining.Split(' '))
        {
            text += LineFor(remaining[range].ToString()) + "\n";
        }

        return text;
    }

    private static string LineFor(string word)
    {
        if(string.CompareOrdinal(word, "P") == 0)
            return Option + " = false:silent";

        if(string.CompareOrdinal(word, "Q") == 0)
            return Option + " = false:suggestion";

        if(string.CompareOrdinal(word, "S") == 0)
            return "dotnet_diagnostic.IDE2000.severity = warning";

        if(string.CompareOrdinal(word, "T") == 0)
            return "dotnet_analyzer_diagnostic.category-Style.severity = warning";

        return word;
    }

    /// <summary>
    /// Deleting the statement between two blank lines makes the run count; an edit of a line beside it does not.
    /// </summary>
    [Fact]
    public void OnlyAChangeInsideTheRunTouchesTheFinding()
    {
        var finding = FindingIn("A.cs", "warning");

        Assert.Single(KeptAfter(finding, LineRange.ForRemovalAfter(6)));
        Assert.Empty(KeptAfter(finding, LineRange.ForLines(5, 5)));
        Assert.Empty(KeptAfter(finding, LineRange.ForLines(8, 8)));
    }

    private static IReadOnlyList<Finding> KeptAfter(Finding finding, LineRange change)
    {
        var file = new ChangedFile { Path = "A.cs", Status = ChangeStatus.Modified, ChangedLines = new LineRange[] { change } };

        return ReachFilter.Keep(new Finding[] { finding }, file);
    }
}