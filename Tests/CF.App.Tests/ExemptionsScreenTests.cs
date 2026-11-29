using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using CF.App.Exemptions;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Rules.Page;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Exemptions;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Services;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The Exemptions screen over a fake scan: the summary, the files in order and the words of a row for each form, the views that narrow
/// the list (those with no reason, a rule chosen, the search), and where "Narrow the rule" lands on Rules and how it comes back.
/// </summary>
public sealed class ExemptionsScreenTests
{
    private static readonly string[] _firstThreePaths = new string[] { "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", "App/CF.App/Rules/RulesViewModel.FileRules.cs", "App/CF.App/Review/SentencePieces.axaml.cs" };
    private static readonly string[] _firstThreeTallies = new string[] { "5", "3", "2" };
    private static readonly bool[] _findingFlags = new bool[] { false, true, false, false };
    private static readonly bool[] _quietNoReasonFlags = new bool[] { false, false, true, false };
    private static readonly string[] _formTexts = new string[] { null, null, "#pragma warning disable", "[SuppressMessage]" };
    private static readonly string[] _mergedLineTexts = new string[] { "2 lines", "2 lines", "line 30" };
    private static readonly string[] _mergedActions = new string[] { "Open at line 10", "Open at line 40", "Open the rule" };
    private static readonly string[] _nineLineActions = new string[] { "Open at line 10", "Open at line 11", "Open at line 12", "Open at line 13", "Open at line 14", "Open at line 15", "Show all 9 lines", "Open the rule" };
    private static readonly string[] _shownAllActions = new string[] { "Open at line 16", "Open at line 17", "Open at line 18", "Open the rule" };
    private static readonly string[] _groupsOfTheSample = new string[] { "Custom rules, 4", "Rules of .editorconfig, 4" };
    private static readonly string[] _panelRuleIds = new string[] { "TEAM001", "TEAM013", "TEAM011", "TEAM012", "CA1822", "CA1051", "IDE0051", "IDE0055" };
    private static readonly string[] _groupsOfTwoRules = new string[] { "Rules of .editorconfig, 1", "Rules the repository does not have, 1" };
    private static readonly string[] _filesWithoutReason = new string[] { "App/CF.App/Review/ReviewViewModel.cs", "Dependencies/CF.Adapters/Git/GitRunner.cs" };
    private static readonly string[] _team001Alone = new string[] { "TEAM001" };
    private static readonly string[] _chosenSentence = new string[] { "For if statement", "where statements in body is 1", "and body fits on one line is true", "require braces is false" };
    private static readonly string[] _team011Files = new string[] { "Dependencies/CF.Adapters/Git/GitRunner.cs", "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", "Dependencies/CF.Core/Review/ExemptionFilter.cs" };
    private static readonly string[] _fileRulesFile = new string[] { "App/CF.App/Rules/RulesViewModel.FileRules.cs" };

    private static string CommitId { get; } = new string('a', 40);

    private static string ScannedFile { get; } = "src/A.cs";

    /// <summary>
    /// The summary, the files with most exemptions first and the words of a row hold for each form of exemption and for one with no
    /// reason; "Open at line n" opens the file under the top of the tree the scan read; over twenty exemptions the files fold.
    /// </summary>
    [AvaloniaFact]
    public async Task SummaryFilesInOrderAndTheWordsOfARowForEachFormAndForNoReasonAndFoldingOverTwentyHold()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;

            using(var host = new ViewHost(new ExemptionsView { DataContext = model }, 1440, 900))
            {
                await model.ShownAsync();
                host.Pump();

                // the head line, the summary with its numbers marked and its button, the panel's head
                Assert.Equal("In the last commit of main, 4f2a91c", model.Meta);
                Assert.Equal("**28** lines set **8** rules aside, in **17** files", model.SummaryMarked);
                Assert.Equal("2 have no reason", model.ButtonText);
                Assert.Equal("8 rules", model.RulesHead);
                Assert.Equal("17 files, most exemptions first", model.FilesLine);

                // the files, the one with most first, equal ones by path; only the first file starts open, with its rows closed
                var files = model.Items.OfType<ExemptionFileViewModel>().ToList();

                Assert.Equal(_firstThreePaths, Paths(files.Take(3)));
                Assert.Equal(_firstThreeTallies, TallyNumbers(files.Take(3)));
                Assert.Equal("exemptions", files[0].TallyWords);
                Assert.Same(files[0], Assert.Single(OpenFiles(files)));

                foreach(var row in files[0].Rows)
                {
                    Assert.False(row.IsOpen);
                }

                // a row: the reason, the rule's title, the form of a pragma or an attribute, the line; the rule is a team rule or a rule of the file
                var first = files[0].Rows[1];

                Assert.Equal("Copied from Sharp Factory's updater, kept as it is there", first.Reason);
                Assert.Equal("No braces around a single-line if", first.RuleTitle);
                Assert.Equal("4 lines", first.LineText);
                Assert.Equal("Lines 208, 241, 263 and 302", first.LinesMeta);
                Assert.True(first.Rule.IsCustom);

                // each form, and no reason: an allow comment with none is a finding; a pragma or an attribute with none is not
                var forms = new ExemptionEntry[]
                {
                    Entry(5, "TEAM001", ExemptionForm.AllowComment, "Generated code keeps its braces"),
                    Entry(9, "TEAM001", ExemptionForm.AllowComment, null),
                    Entry(20, "CA1822", ExemptionForm.Pragma, null),
                    Entry(30, "CA1031", ExemptionForm.SuppressMessage, "The caller reports it")
                };

                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, forms)).Answer;
                await model.ShownAsync();
                host.Pump();
                var rows = model.Items.OfType<ExemptionRowViewModel>().ToList();

                Assert.Equal(_findingFlags, FindingFlags(rows));
                Assert.Equal(_quietNoReasonFlags, QuietNoReasonFlags(rows));
                Assert.Equal(_formTexts, FormTexts(rows));
                Assert.Equal("No reason given", rows[1].NoReason);
                Assert.Equal("No braces around a single-line if", rows[1].RuleTitle);
                Assert.Equal("**This line is a finding:** an exemption needs a reason. Write why after the rule: `// commitfence:allow TEAM001: ` and the reason.", rows[1].HintMarked);
                Assert.False(rows[3].Rule.IsKnown);
                var fileHeader = Assert.Single(host.FindAll<Button>(new ControlWithClass("exfile").Matches));
                var findings = Assert.Single(host.FindAll<TextBlock>(new VisibleTextEqualShowingData("1 finding", fileHeader.DataContext).Matches));

                Assert.Equal(new FileHeaderWords("1 finding", "src/A.cs, 4 exemptions, expanded, 1 finding"), new FileHeaderWords(findings.Text, AutomationProperties.GetName(fileHeader)));

                // "Open at line n" resolves the path against the top of the working tree the scan read, not the folder the app was opened on
                var work = Path.Combine(Path.GetTempPath(), "shop-top");
                var kept = new ExemptionEntry[] { Entry(5, "TEAM001", ExemptionForm.AllowComment, "Kept") };

                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, kept, work)).Answer;
                await model.ShownAsync();
                var opened = new OpenLineRequests();

                model.OpenLineRequested += opened.OnOpenLineRequested;
                Assert.Single(model.Items.OfType<ExemptionRowViewModel>()).Actions[0].Command.Execute(null);
                Assert.Equal(new OpenLineRequest[] { new OpenLineRequest(Path.Combine(work, "src", "A.cs"), 5) }, opened.Requests);

                // over twenty exemptions every file but the first starts folded, and the list of a long scan recycles its rows
                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionSamples.Many(60, 8)).Answer;
                await model.ShownAsync();
                host.Pump();
                files = model.Items.OfType<ExemptionFileViewModel>().ToList();
                Assert.Equal(50, files.Count);
                Assert.Single(OpenFiles(files));
                Assert.StartsWith("And 10 more files with 8 exemptions each.", Assert.IsType<ExemptionTailViewModel>(model.Items[model.Items.Count - 1]).Text, StringComparison.Ordinal);
                model.ToggleAllCommand.Execute(null);
                host.Pump();
                Assert.True(model.Items.Count > 400);
                Assert.InRange(host.FindAll<Button>(new ControlWithClass("exrow").Matches).Count, 1, 60);
            }
        }
    }

    /// <summary>
    /// Rows of one rule with the same reason, its spaces at the ends trimmed, merge into one row with all their lines; the search keeps
    /// the lines of every matching row; a row of many lines offers six and "Show all", which moves the keyboard on to the rest.
    /// </summary>
    [AvaloniaFact]
    public async Task RowsMergeByRuleAndTrimmedReasonAndSearchKeepsEveryMatchingRowsLine()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;

            using(var host = new ViewHost(new ExemptionsView { DataContext = model }, 1440, 900))
            {
                var entries = new ExemptionEntry[]
                {
                    Entry(40, "TEAM001", ExemptionForm.AllowComment, "Kept "),
                    Entry(20, "TEAM001", ExemptionForm.AllowComment, null),
                    Entry(10, "TEAM001", ExemptionForm.AllowComment, "Kept"),
                    Entry(30, "TEAM011", ExemptionForm.AllowComment, "Kept"),
                    Entry(50, "TEAM001", ExemptionForm.AllowComment, null)
                };

                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, entries)).Answer;
                await model.ShownAsync();
                host.Pump();

                var file = Assert.Single(model.Items.OfType<ExemptionFileViewModel>());

                Assert.Equal(new FileTally("5", "exemptions"), FileTally.Of(file));
                Assert.Equal(_mergedLineTexts, LineTexts(file.Rows));
                Assert.Equal("Lines 10 and 40", file.Rows[0].LinesMeta);
                Assert.Equal("Lines 20 and 50", file.Rows[1].LinesMeta);
                Assert.Equal("No reason given", file.Rows[1].NoReason);
                var merged = file.Rows[0];
                var row = Assert.Single(host.FindAll<Button>(new ControlWithClassShowingData("exrow", file.Rows[0]).Matches));

                Assert.Equal("TEAM001, Kept, 2 lines: 10 and 40, folded", AutomationProperties.GetName(row));
                row.Command.Execute(null);
                host.Pump();
                Assert.Equal("TEAM001, Kept, 2 lines: 10 and 40, expanded", AutomationProperties.GetName(row));
                var excerpt = Assert.Single(host.FindAll<FileLines>(ShownControl.Matches));

                Assert.Same(merged.ExcerptLines, excerpt.ItemsSource);
                Assert.Equal(10, Assert.Single(CurrentLines(merged.ExcerptLines)).Number);
                Assert.Equal(_mergedActions, ActionTexts(merged.Actions));

                model.SearchText = "Kept ";
                file = Assert.Single(model.Items.OfType<ExemptionFileViewModel>());
                Assert.Equal(new FileTally("2", "of 5 exemptions"), FileTally.Of(file));
                Assert.False(file.HasFindings);
                Assert.Equal("Lines 10 and 40", Assert.Single(file.Rows).LinesMeta);

                model.SearchText = string.Empty;
                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, KeptEntriesOnLines(10, 9))).Answer;
                await model.ShownAsync();
                merged = Assert.Single(model.Items.OfType<ExemptionRowViewModel>());
                Assert.Equal("Lines 10, 11, 12 and 6 more", merged.LinesMeta);
                Assert.Equal(_nineLineActions, ActionTexts(merged.Actions));
                var showAll = Assert.Single(QuietActions(merged.Actions));

                merged.IsOpen = true;
                host.Pump();
                var showAllButton = host.Find<Button>(new VisibleControlShowingData(showAll).Matches);

                Assert.True(showAllButton.Focus(NavigationMethod.Tab));
                host.Press(PhysicalKey.Enter);
                host.Pump();
                Assert.Equal(_shownAllActions, ActionTexts(merged.Actions.Skip(6)));
                var next = host.Find<Button>(new VisibleControlShowingData(merged.Actions[6]).Matches);

                Assert.True(next.IsFocused);
                host.Press(PhysicalKey.Tab);
                Assert.Equal("Open at line 17", AutomationProperties.GetName(Assert.IsType<Button>(FocusedElement.In(host))));
            }
        }
    }

    /// <summary>
    /// A finding opens on its own line, a quiet exemption with no reason keeps its line, and the same entry twice on one line has one
    /// action.
    /// </summary>
    [AvaloniaFact]
    public async Task FindingsOpenOnTheirOwnLinesAndRepeatedEntriesOnALineHaveOneAction()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var entries = new ExemptionEntry[]
            {
                Entry(10, "TEAM001", ExemptionForm.Pragma, null),
                Entry(20, "TEAM001", ExemptionForm.AllowComment, null),
                Entry(30, "TEAM001", ExemptionForm.SuppressMessage, "Kept"),
                Entry(30, "TEAM001", ExemptionForm.SuppressMessage, "Kept")
            };

            shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, entries)).Answer;
            var model = shell.Model.Exemptions;

            await model.ShownAsync();

            var file = Assert.Single(model.Items.OfType<ExemptionFileViewModel>());

            Assert.Equal("1 finding", file.FindingsText);
            Assert.Equal("4", file.TallyNumber);
            var finding = Assert.Single(FindingRows(file.Rows));

            Assert.Equal(20, Assert.Single(CurrentLines(finding.ExcerptLines)).Number);
            Assert.Equal("Open at line 20", Assert.Single(LineOpeningActions(finding.Actions)).Text);
            Assert.True(HasQuietRowWithoutReason(file.Rows, "line 10"));
            var repeated = Assert.Single(RowsWithReason(file.Rows));

            Assert.Equal("line 30", repeated.LineText);
            Assert.Equal("Open at line 30", Assert.Single(LineOpeningActions(repeated.Actions)).Text);
        }
    }

    /// <summary>
    /// The panel groups the rules by where they come from, the bars of rules with as many exemptions are as long, and the arrow keys
    /// move across the headings from one rule to the next.
    /// </summary>
    [AvaloniaFact]
    public async Task RulesAreGroupedBySourceAndTheKeyboardMovesAcrossHeadings()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;

            using(var host = new ViewHost(new ExemptionsView { DataContext = model }, 760, 1000))
            {
                await model.ShownAsync();
                host.Pump();

                Assert.Empty(VisibleGroupNames(host));
                var toggle = host.Find<Button>(new ControlWithName("PanelToggleButton").Matches);

                toggle.Command.Execute(null);
                host.Pump();

                Assert.Equal(_groupsOfTheSample, VisibleGroupNames(host));
                var rows = host.FindAll<Button>(new VisibleControlWithClass("exrule").Matches);

                Assert.Equal(_panelRuleIds, RuleIdsOf(rows));
                Assert.EndsWith(", Custom rule", AutomationProperties.GetName(rows[3]), StringComparison.Ordinal);
                Assert.EndsWith(", Rule of .editorconfig", AutomationProperties.GetName(rows[4]), StringComparison.Ordinal);
                var bars = BarsByRuleId(host.FindAll<ExemptionBar>(ShownControl.Matches));

                Assert.Equal(bars["TEAM001"].Bounds.Width, bars["TEAM013"].Bounds.Width);
                rows[3].Focus();
                host.Press(PhysicalKey.ArrowDown);
                Assert.True(rows[4].IsFocused);
                host.Press(PhysicalKey.ArrowUp);
                Assert.True(rows[3].IsFocused);
                host.Press(PhysicalKey.Tab, RawInputModifiers.Shift);
                Assert.True(toggle.IsFocused);

                var twoRules = new ExemptionEntry[]
                {
                    Entry(5, "CA1822", ExemptionForm.Pragma, "Kept"),
                    Entry(6, "OLD001", ExemptionForm.Pragma, "Kept")
                };

                shell.Exemptions.Answer = new FixedExemptionScan(ExemptionScan.Of("main", CommitId, twoRules)).Answer;
                await model.ShownAsync();
                host.Pump();
                Assert.Equal(_groupsOfTwoRules, VisibleGroupNames(host));
            }
        }
    }

    /// <summary>
    /// The bar of a rule shows both its neutral and its red segment, however small one of them is, within the length it has.
    /// </summary>
    /// <param name="available">The length the bar has.</param>
    /// <param name="redFraction">The part of the bar that is red.</param>
    /// <param name="neutral">The length of the neutral segment the bar draws.</param>
    /// <param name="red">The length of the red segment the bar draws.</param>
    [AvaloniaTheory]
    [InlineData(56, 1.0 / 7, 46, 10)]
    [InlineData(21, 6.0 / 7, 4, 17)]
    [InlineData(84, 1.0 / 7, 72, 12)]
    public void TheBarMakesBothSegmentsVisibleWithinTheSameLength(double available, double redFraction, double neutral, double red)
    {
        var bar = new ExemptionBar { Fraction = 1, RedFraction = redFraction };
        var widths = bar.SegmentWidths(available);

        Assert.Equal(neutral, widths.Neutral, 8);
        Assert.Equal(red, widths.Red, 8);
    }

    /// <summary>
    /// "2 have no reason" narrows the list to those two and Clear brings every file back; a rule chosen in the panel narrows the files
    /// to its own and shows "The rule chosen", and Escape ends the choice.
    /// </summary>
    [AvaloniaFact]
    public async Task NoReasonNarrowsTheListAndClearRestoresItAndARuleChosenNarrowsTheFilesAndEscEndsIt()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;

            using(var host = new ViewHost(new ExemptionsView { DataContext = model }, 1440, 900))
            {
                await model.ShownAsync();
                host.Pump();

                // "2 have no reason": the list is those two, each open, and the clear button says how many it shows again
                host.Find<Button>(new ControlWithName("WithoutReasonButton").Matches).Command.Execute(null);
                host.Pump();

                Assert.Equal("**2** exemptions have no reason", model.SummaryMarked);
                Assert.Equal(_filesWithoutReason, Paths(model.Items.OfType<ExemptionFileViewModel>()));

                foreach(var row in model.Items.OfType<ExemptionRowViewModel>())
                {
                    Assert.True(row.IsOpen && row.IsFinding);
                }

                Assert.Equal("Show all 28 exemptions", model.ClearName);
                host.Find<Button>(new ControlWithName("ClearFilterButton").Matches).Command.Execute(null);
                host.Pump();
                Assert.False(model.HasFilter);
                Assert.Equal(17, model.Items.OfType<ExemptionFileViewModel>().ToList().Count);

                // a rule chosen in the panel: the other rows keep their words, the files are its own, and "The rule chosen" shows
                RuleRowWithId(model.RuleRows, "TEAM001").ChooseCommand.Execute(null);
                host.Pump();
                Assert.Equal("**7** lines set TEAM001 aside, in **4** files", model.SummaryMarked);
                Assert.Equal("1 of 8 rules shown", model.RulesHead);
                Assert.Equal("4 files with exemptions of TEAM001, most first", model.FilesLine);
                Assert.Equal(_team001Alone, ChosenRuleIds(model.RuleRows));
                Assert.Equal(7, CountSteppedBack(model.RuleRows));
                Assert.Equal("1 without a reason", RuleRowWithId(model.RuleRows, "TEAM011").WithoutReasonText);
                var chosen = model.Chosen;

                Assert.Equal("Custom rule", chosen.TagText);
                Assert.Equal("Narrow the rule", chosen.ButtonText);
                Assert.Equal("7 lines set it aside, 5 of them in Dependencies/CF.Adapters/Updates. Narrow the rule opens it on Rules with a new condition, so it stops reaching code it should leave alone.", chosen.Aside);
                Assert.Equal(_chosenSentence, SpokenPieces(chosen.Sentence));
                var updater = model.Items.OfType<ExemptionFileViewModel>().ToList()[0];

                Assert.Equal(new FileTally("4", "of 5 exemptions"), FileTally.Of(updater));
                Assert.True(host.Find<Border>(new ControlWithName("ChosenBox").Matches).IsEffectivelyVisible);

                // a rule of the file has no sentence and its button opens it; Esc ends the choice
                RuleRowWithId(model.RuleRows, "CA1822").ChooseCommand.Execute(null);
                Assert.Equal("Set in .editorconfig, line 8.", model.Chosen.SetIn);
                Assert.Equal("Open the rule", model.Chosen.ButtonText);
                host.Find<TextBox>(new ControlWithName("Search").Matches).Focus();
                host.Pump();
                host.Press(PhysicalKey.Escape);
                Assert.False(model.HasFilter);
                Assert.Null(model.Chosen);
                var chosenBox = host.Find<Border>(new ControlWithName("ChosenBox").Matches);

                Assert.False(chosenBox != null && chosenBox.IsEffectivelyVisible);
            }
        }
    }

    /// <summary>
    /// "Narrow the rule" opens the rule on Rules with one empty condition added and the strip that names Exemptions, writes nothing,
    /// and "Back to Exemptions" returns with the rule still chosen; discarding the edit takes the strip away.
    /// </summary>
    [AvaloniaFact]
    public async Task NarrowTheRuleLandsOnRulesWithANewEmptyConditionAndTheStripAndBackReturnsWithTheRuleChosen()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;
            var settings = Path.Combine(shell.RepositoryPath, "commitfence.json");
            var before = File.ReadAllText(settings);

            using(var host = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                shell.Model.CurrentScreen = Screen.Exemptions;
                await model.ScanAsync();
                host.Pump();
                RuleRowWithId(model.RuleRows, "TEAM001").ChooseCommand.Execute(null);

                // the rule opens on Rules, selected, with one empty condition added to its where clause, its property picker open, and the strip
                model.Chosen.ActCommand.Execute(null);
                host.Pump();

                Assert.Equal(Screen.Rules, shell.Model.CurrentScreen);
                var page = shell.Model.Rules.CurrentPage;

                Assert.Equal("TEAM001", page.Id);
                Assert.Equal("**From Exemptions.** 7 lines set this rule aside, 5 of them in Dependencies/CF.Adapters/Updates. Add a condition so it stops reaching them; nothing is saved until Save rule.", page.OriginText);
                var conditions = page.WhereFlow.OfType<ConditionViewModel>().ToList();

                Assert.Equal(3, conditions.Count);
                Assert.True(conditions[conditions.Count - 1].IsEmpty);
                Assert.True(conditions[conditions.Count - 1].PropertyPicker.IsOpen);
                Assert.True(page.IsDirty);
                Assert.Equal(before, File.ReadAllText(settings));
                Assert.NotNull(host.Find<Button>(new VisibleControlNamed("Back to Exemptions").Matches));

                // "Back to Exemptions" returns with the rule still chosen
                page.BackToOriginCommand.Execute(null);
                await model.ScanAsync();
                host.Pump();
                Assert.Equal(Screen.Exemptions, shell.Model.CurrentScreen);
                Assert.NotNull(model.Chosen);
                Assert.Equal("TEAM001", model.Chosen.RuleId);

                // discarding the edit takes the strip away
                shell.Model.ShowRules();
                page.DiscardCommand.Execute(null);
                Assert.False(page.HasOrigin);
                Assert.Equal(2, page.WhereFlow.OfType<ConditionViewModel>().ToList().Count);
            }
        }
    }

    /// <summary>
    /// The search narrows the files by a rule's id, a path or a reason, and says so in place of the files when nothing matches, until
    /// "Clear the search" brings them back.
    /// </summary>
    [AvaloniaFact]
    public async Task TheSearchNarrowsByIdPathAndReasonAndSaysWhenNothingMatches()
    {
        using(var shell = new ShellHost(new ShellHostParts
        {
            Settings = SettingsText.Exempted,
            FileRules = FileRules()
        }))
        {
            var model = shell.Model.Exemptions;

            using(var host = new ViewHost(new ExemptionsView { DataContext = model }, 1440, 900))
            {
                await model.ShownAsync();
                host.Pump();

                // by the rule's id: every file that has one, with only those exemptions in its tally
                model.SearchText = "team011";

                Assert.Equal(_team011Files, Paths(model.Items.OfType<ExemptionFileViewModel>()));
                var updater = Assert.Single(FilesEndingWith(model.Items.OfType<ExemptionFileViewModel>(), "ReleaseUpdater.cs"));

                Assert.Equal(new FileTally("1", "of 5 exemptions"), FileTally.Of(updater));

                // by the path, by the reason
                model.SearchText = "Motion";
                Assert.Empty(model.Items.OfType<ExemptionFileViewModel>());
                model.SearchText = "FileRules";
                Assert.Equal(_fileRulesFile, Paths(model.Items.OfType<ExemptionFileViewModel>()));
                model.SearchText = "plug-in contract";
                Assert.Equal(_fileRulesFile, Paths(model.Items.OfType<ExemptionFileViewModel>()));

                // nothing found: the words stand in place of the files, and "Clear the search" brings them back
                model.SearchText = "zzz";
                host.Pump();
                Assert.True(model.HasNothingFound);
                Assert.Equal("“zzz”", model.NothingFoundText);
                Assert.Empty(model.Items.OfType<ExemptionFileViewModel>());
                Assert.True(host.Find<StackPanel>(new ControlWithName("NothingFound").Matches).IsEffectivelyVisible);
                Assert.Equal("No exemption matches", Assert.Single(host.FindAll<TextBlock>(new VisibleTextEqual("No exemption matches").Matches)).Text);
                model.ClearSearchCommand.Execute(null);
                host.Pump();
                Assert.False(model.HasNothingFound);
                Assert.Equal(17, model.Items.OfType<ExemptionFileViewModel>().ToList().Count);
            }
        }
    }

    private static ExemptionEntry Entry(int line, string rule, ExemptionForm form, string reason)
    {
        return new ExemptionEntry(ScannedFile, line)
        {
            RuleId = rule,
            Form = form,
            Reason = reason,
            IsFinding = form == ExemptionForm.AllowComment && reason == null,
            Lines = new FileLine[] { new FileLine(line, "// the line") }
        };
    }

    private static List<ExemptionEntry> KeptEntriesOnLines(int firstLine, int count)
    {
        var entries = new List<ExemptionEntry>();

        for(var i = 0; i < count; i++)
        {
            entries.Add(Entry(firstLine + i, "TEAM001", ExemptionForm.AllowComment, "Kept"));
        }

        return entries;
    }

    private static FileRule[] FileRules()
    {
        return new FileRule[]
        {
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1822",
                Title = "Mark members as static",
                State = FileRuleState.On,
                Severity = Severity.Warn,
                Line = 8,
                Setting = "warning"
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0055",
                Title = "Fix formatting",
                State = FileRuleState.On,
                Severity = Severity.Block,
                Line = 14
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "CA1051",
                Title = "Do not declare visible instance fields",
                State = FileRuleState.On,
                Severity = Severity.Warn,
                Line = 20
            }),
            RulesHost.FileRule(new FileRuleSample
            {
                Id = "IDE0051",
                Title = "Remove unused private members",
                State = FileRuleState.On,
                Severity = Severity.Warn,
                Line = 26
            })
        };
    }

    private static List<string> Paths(IEnumerable<ExemptionFileViewModel> files)
    {
        var paths = new List<string>();

        foreach(var file in files)
        {
            paths.Add(file.Path);
        }

        return paths;
    }

    private static List<string> TallyNumbers(IEnumerable<ExemptionFileViewModel> files)
    {
        var numbers = new List<string>();

        foreach(var file in files)
        {
            numbers.Add(file.TallyNumber);
        }

        return numbers;
    }

    private static List<ExemptionFileViewModel> OpenFiles(List<ExemptionFileViewModel> files)
    {
        var open = new List<ExemptionFileViewModel>();

        foreach(var file in files)
        {
            if(file.IsOpen)
                open.Add(file);
        }

        return open;
    }

    private static List<ExemptionFileViewModel> FilesEndingWith(IEnumerable<ExemptionFileViewModel> files, string end)
    {
        var matches = new List<ExemptionFileViewModel>();

        foreach(var file in files)
        {
            if(file.Path.EndsWith(end, StringComparison.Ordinal))
                matches.Add(file);
        }

        return matches;
    }

    private static List<bool> FindingFlags(List<ExemptionRowViewModel> rows)
    {
        var flags = new List<bool>();

        foreach(var row in rows)
        {
            flags.Add(row.IsFinding);
        }

        return flags;
    }

    private static List<bool> QuietNoReasonFlags(List<ExemptionRowViewModel> rows)
    {
        var flags = new List<bool>();

        foreach(var row in rows)
        {
            flags.Add(row.HasQuietNoReason);
        }

        return flags;
    }

    private static List<string> FormTexts(List<ExemptionRowViewModel> rows)
    {
        var texts = new List<string>();

        foreach(var row in rows)
        {
            texts.Add(row.FormText);
        }

        return texts;
    }

    private static List<string> LineTexts(IReadOnlyList<ExemptionRowViewModel> rows)
    {
        var texts = new List<string>();

        foreach(var row in rows)
        {
            texts.Add(row.LineText);
        }

        return texts;
    }

    private static List<ExemptionRowViewModel> FindingRows(IReadOnlyList<ExemptionRowViewModel> rows)
    {
        var findings = new List<ExemptionRowViewModel>();

        foreach(var row in rows)
        {
            if(row.IsFinding)
                findings.Add(row);
        }

        return findings;
    }

    private static List<ExemptionRowViewModel> RowsWithReason(IReadOnlyList<ExemptionRowViewModel> rows)
    {
        var withReason = new List<ExemptionRowViewModel>();

        foreach(var row in rows)
        {
            if(row.HasReason)
                withReason.Add(row);
        }

        return withReason;
    }

    private static bool HasQuietRowWithoutReason(IReadOnlyList<ExemptionRowViewModel> rows, string lineText)
    {
        foreach(var row in rows)
        {
            if(row.HasQuietNoReason && string.CompareOrdinal(row.LineText, lineText) == 0)
                return true;
        }

        return false;
    }

    private static List<FileLineViewModel> CurrentLines(IReadOnlyList<FileLineViewModel> lines)
    {
        var current = new List<FileLineViewModel>();

        foreach(var line in lines)
        {
            if(line.IsCurrent)
                current.Add(line);
        }

        return current;
    }

    private static List<string> ActionTexts(IEnumerable<ExemptionRowAction> actions)
    {
        var texts = new List<string>();

        foreach(var action in actions)
        {
            texts.Add(action.Text);
        }

        return texts;
    }

    private static List<ExemptionRowAction> QuietActions(IReadOnlyList<ExemptionRowAction> actions)
    {
        var quiet = new List<ExemptionRowAction>();

        foreach(var action in actions)
        {
            if(action.IsQuiet)
                quiet.Add(action);
        }

        return quiet;
    }

    private static List<ExemptionRowAction> LineOpeningActions(IReadOnlyList<ExemptionRowAction> actions)
    {
        var opening = new List<ExemptionRowAction>();

        foreach(var action in actions)
        {
            if(action.OpensLine)
                opening.Add(action);
        }

        return opening;
    }

    private static List<string> VisibleGroupNames(ViewHost host)
    {
        var names = new List<string>();

        foreach(var block in host.FindAll<TextBlock>(IsShownGroupHeading))
        {
            names.Add(AutomationProperties.GetName(block));
        }

        return names;
    }

    private static bool IsShownGroupHeading(TextBlock block)
    {
        return block.IsEffectivelyVisible && block.DataContext is ExemptionRuleGroupHeading && AutomationProperties.GetName(block) != null;
    }

    private static string RuleIdOf(Control control)
    {
        return Assert.IsType<ExemptionRuleRowViewModel>(control.DataContext).RuleId;
    }

    private static List<string> RuleIdsOf(IReadOnlyList<Button> rows)
    {
        var ids = new List<string>();

        foreach(var row in rows)
        {
            ids.Add(RuleIdOf(row));
        }

        return ids;
    }

    private static FrozenDictionary<string, ExemptionBar> BarsByRuleId(IReadOnlyList<ExemptionBar> bars)
    {
        var byRuleId = new Dictionary<string, ExemptionBar>(StringComparer.Ordinal);

        foreach(var bar in bars)
        {
            byRuleId.Add(RuleIdOf(bar), bar);
        }

        return byRuleId.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static ExemptionRuleRowViewModel RuleRowWithId(IReadOnlyList<ExemptionRuleRowViewModel> rows, string ruleId)
    {
        var matches = new List<ExemptionRuleRowViewModel>();

        foreach(var row in rows)
        {
            if(string.CompareOrdinal(row.RuleId, ruleId) == 0)
                matches.Add(row);
        }

        return Assert.Single(matches);
    }

    private static List<string> ChosenRuleIds(IReadOnlyList<ExemptionRuleRowViewModel> rows)
    {
        var ids = new List<string>();

        foreach(var row in rows)
        {
            if(row.IsChosen)
                ids.Add(row.RuleId);
        }

        return ids;
    }

    private static int CountSteppedBack(IReadOnlyList<ExemptionRuleRowViewModel> rows)
    {
        var count = 0;

        foreach(var row in rows)
        {
            if(row.IsSteppedBack)
                count++;
        }

        return count;
    }

    private static List<string> SpokenPieces(IReadOnlyList<SentencePieceViewModel> pieces)
    {
        var spoken = new List<string>();

        foreach(var piece in pieces)
        {
            spoken.Add(piece.Spoken);
        }

        return spoken;
    }
}