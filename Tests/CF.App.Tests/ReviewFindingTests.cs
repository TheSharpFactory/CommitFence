using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The findings of the Review screen: where each one says it comes from, the source it shows, the way to its rule and the filter
/// by rule. The review is a double that answers what the test says.
/// </summary>
public sealed class ReviewFindingTests
{
    private static string UnrelatedWorkingText { get; } = "working tree line";

    /// <summary>
    /// A finding of the rules of .editorconfig names the setting that scopes it and opens that line of the file.
    /// </summary>
    [AvaloniaFact]
    public async Task FindingNamesItsScopedSourceAndOpensThatLine()
    {
        using(var host = new ShellHost(new ShellHostParts { FileRules = new FileRule[] { RulesHost.ScopedRule() } }))
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "tests/Unit/C.cs",
                    Line = 9,
                    RuleId = "IDE0055",
                    Severity = Severity.Warn,
                    Source = FindingSource.EditorConfig
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("tests/Unit/C.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            host.Model.ShowReview();
            await host.Model.Review.RunCommand.ExecuteAsync(null);

            var finding = Assert.Single(Assert.Single(host.Model.Review.FileGroups).Findings);

            Assert.Equal("Warns", finding.EffectWord);
            Assert.Equal("From .editorconfig, set for tests/**/*.cs on line 18. It only warns, so it does not stop this push.", finding.SourceLine);
            Assert.Equal("Open .editorconfig at line 18", finding.OpenLineText);
            var opened = new OpenLineRequests();

            host.Model.Review.OpenLineRequested += opened.OnOpenLineRequested;
            finding.OpenLineCommand.Execute(null);
            Assert.Equal(18, opened.Last.Line);
        }
    }

    /// <summary>
    /// An open finding shows the lines of the source as they were reviewed, not the lines of the working tree.
    /// </summary>
    [Fact]
    public async Task FindingShowsReviewedSource()
    {
        using(var host = new ReviewHost())
        {
            Directory.CreateDirectory(Path.Combine(host.RepositoryPath, "src"));
            var workingText = ReviewedText.CommentLines(UnrelatedWorkingText, 6);

            File.WriteAllText(Path.Combine(host.RepositoryPath, "src", "a.cs"), workingText);
            var snapshot = ReviewedText.CommentLines("reviewed line", 6);
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Warned,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "src/a.cs",
                    Line = 3,
                    RuleId = "TEAM002",
                    Severity = Severity.Warn
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("src/a.cs") },
                Sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["src/a.cs"] = snapshot }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;

            await host.RunAsync();

            var finding = Assert.Single(Assert.Single(host.Model.FileGroups).Findings);

            finding.ToggleCommand.Execute(null);

            Assert.True(finding.IsOpen);
            var lines = ShownLinesOf(finding.Lines);

            Assert.Equal(new ShownCodeLine(3, "// reviewed line 3", true), SingleLineNumbered(lines, 3));
            Assert.Single(BreakingLinesOf(lines));

            foreach(var line in lines)
            {
                Assert.StartsWith("// reviewed line", line.Text, StringComparison.Ordinal);
            }

            Assert.False(AnyLineContains(lines, UnrelatedWorkingText));
        }
    }

    /// <summary>
    /// The way from a finding to its rule opens the rule page of the team or the page of the setting of .editorconfig, by where the
    /// finding comes from.
    /// </summary>
    /// <param name="ruleId">The rule of the finding.</param>
    /// <param name="isTeamRule">Whether the rule is one of the team's, not one of .editorconfig.</param>
    [AvaloniaTheory]
    [InlineData("TEAM001", true)]
    [InlineData("CA1000", false)]
    public async Task OpenFindingNavigatesToItsRulePage(string ruleId, bool isTeamRule)
    {
        // the rule of .editorconfig is in the service before the window model is made, so that every listing has it, the one the
        // model's constructor starts included; its arrival is posted to this thread and cannot come before the wait below
        using(var host = new ShellHost(new ShellHostParts
        {
            FileRules = new FileRule[] { FileRule.ForCSharp(new CSharpFileRuleRequest { Id = "CA1000", Title = "Do not declare static members on generic types", Setting = "error", State = FileRuleState.On, Severity = Severity.Block, File = ".editorconfig", Line = 4 }) }
        }))
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "a.cs",
                    Line = 3,
                    RuleId = ruleId,
                    Severity = Severity.Block,
                    Source = isTeamRule ? FindingSource.CodeRule : FindingSource.EditorConfig
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            host.Model.ShowReview();
            await Signals.FileRulesArrived(host.Model.Rules);
            await host.Model.Review.RunCommand.ExecuteAsync(null);

            var finding = Assert.Single(Assert.Single(host.Model.Review.FileGroups).Findings);

            Assert.True(finding.CanOpenRule);
            finding.OpenRuleCommand.Execute(null);

            Assert.True(host.Model.ShowsRules);
            if(isTeamRule)
            {
                Assert.NotNull(host.Model.Rules.SelectedRule);
                Assert.Equal(ruleId, host.Model.Rules.SelectedRule.Id);
                Assert.NotNull(host.Model.Rules.CurrentPage);
                Assert.Equal(ruleId, host.Model.Rules.CurrentPage.Id);
            }
            else
            {
                Assert.NotNull(host.Model.Rules.SelectedFileRule);
                Assert.Equal(ruleId, host.Model.Rules.SelectedFileRule.Id);
                Assert.Equal(ruleId, host.Model.Rules.FileRules.Page.Id);
                Assert.True(host.Model.Rules.ShowsFilePage);
            }
        }
    }

    /// <summary>
    /// Choosing a rule in the counts keeps only the findings of that rule and marks the filter, and clearing it brings every finding back.
    /// </summary>
    [Fact]
    public async Task RuleFilterRestrictsAndRestoresFindings()
    {
        using(var host = new ReviewHost())
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[]
                {
                    Samples.Finding(new FindingSample
                    {
                        File = "a.cs",
                        Line = 3,
                        RuleId = "TEAM001",
                        Severity = Severity.Block
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "a.cs",
                        Line = 5,
                        RuleId = "TEAM001",
                        Severity = Severity.Block
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "a.cs",
                        Line = 9,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    }),
                    Samples.Finding(new FindingSample
                    {
                        File = "b.cs",
                        Line = 4,
                        RuleId = "TEAM002",
                        Severity = Severity.Warn
                    })
                },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs"), Samples.Reviewed("b.cs") }
            });

            host.Review.Result = new FixedReviewResult(result).Answer;
            var model = host.Model;

            model.SelectedChoice = model.Choices[2];
            await host.RunAsync();

            var expectedRules = new string[] { "TEAM001", "TEAM002" };

            Assert.Equal(expectedRules, RuleIdsOf(model.RuleCount.Rows));
            Assert.Equal(2, model.FileGroups.Count);

            model.RuleCount.Rows[0].ChooseCommand.Execute(null);

            Assert.Equal("TEAM001", model.RuleCount.ChosenRule);
            var group = Assert.Single(model.FileGroups);

            Assert.Equal("a.cs", group.Path);
            var expectedLines = new int[] { 3, 5 };

            Assert.Equal(expectedLines, LinesOf(group.Findings));
            Assert.True(ShowsFilter(model.Verdict.Counts));

            model.RuleCount.ClearCommand.Execute(null);

            Assert.Null(model.RuleCount.ChosenRule);
            var expectedPaths = new string[] { "a.cs", "b.cs" };

            Assert.Equal(expectedPaths, ShownPaths.OfGroups(model.FileGroups));
            Assert.Equal(4, TotalOf(model.FileGroups));
            Assert.False(ShowsFilter(model.Verdict.Counts));
        }
    }

    private static List<ShownCodeLine> ShownLinesOf(IReadOnlyList<CodeLineViewModel> lines)
    {
        var shown = new List<ShownCodeLine>();

        foreach(var line in lines)
        {
            var text = string.Empty;

            foreach(var segment in line.Segments)
            {
                text += segment.Text;
            }

            shown.Add(new ShownCodeLine(line.Number, text, line.IsBreaking));
        }

        return shown;
    }

    private static ShownCodeLine SingleLineNumbered(IReadOnlyList<ShownCodeLine> lines, int number)
    {
        var matches = new List<ShownCodeLine>();

        foreach(var line in lines)
        {
            if(line.Number == number)
                matches.Add(line);
        }

        return Assert.Single(matches);
    }

    private static List<ShownCodeLine> BreakingLinesOf(IReadOnlyList<ShownCodeLine> lines)
    {
        var breaking = new List<ShownCodeLine>();

        foreach(var line in lines)
        {
            if(line.IsBreaking)
                breaking.Add(line);
        }

        return breaking;
    }

    private static bool AnyLineContains(IReadOnlyList<ShownCodeLine> lines, string text)
    {
        foreach(var line in lines)
        {
            if(line.Text.Contains(text, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<RuleRowViewModel> rows)
    {
        var ids = new List<string>();

        foreach(var row in rows)
        {
            ids.Add(row.RuleId);
        }

        return ids;
    }

    private static List<int> LinesOf(IReadOnlyList<FindingViewModel> findings)
    {
        var lines = new List<int>();

        foreach(var finding in findings)
        {
            lines.Add(finding.Line.Value);
        }

        return lines;
    }

    private static bool ShowsFilter(IReadOnlyList<CountPieceViewModel> pieces)
    {
        foreach(var piece in pieces)
        {
            if(piece.IsFilter)
                return true;
        }

        return false;
    }

    private static int TotalOf(IReadOnlyList<FileGroupViewModel> groups)
    {
        var total = 0;

        foreach(var group in groups)
        {
            total += group.Total;
        }

        return total;
    }
}