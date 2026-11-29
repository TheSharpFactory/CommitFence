using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Rules;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// What the rule page adds: where the rule applies, what a finding says and why, several requirements, and the comparisons the
/// property's type offers. The real rule service writes the settings file; only the files of the repository are the test's.
/// </summary>
public sealed class RulesPageFieldsTests
{
    private static readonly string[] _numberComparisons = new string[] { "Is", "IsOneOf", "IsNot", "AtMost", "AtLeast", "Between" };
    private static readonly string[] _textComparisons = new string[] { "Is", "IsOneOf", "IsNot", "Matches" };
    private static readonly string[] _flagValues = new string[] { "true", "false" };
    private static readonly string[] _storedPaths = new string[] { "src/Billing/**", "src/Other/**" };
    private static readonly string[] _twoRequirements = new string[] { "documentationPresent is true", "parameterCount is at most 5" };
    private static readonly string[] _lastRequirement = new string[] { "parameterCount is at most 5" };
    private static readonly string[] _runAlone = new string[] { "Run" };
    private static readonly string[] _runAndStart = new string[] { "Run", "Start" };
    private static readonly string[] _asyncPattern = new string[] { "*Async" };
    private static readonly string[] _oneAlone = new string[] { "1" };
    private static readonly string[] _threeAlone = new string[] { "3" };
    private static readonly string[] _fiveAlone = new string[] { "5" };
    private static readonly string[] _oneAndFive = new string[] { "1", "5" };
    private static readonly string[] _fiftyAndFive = new string[] { "50", "5" };

    /// <summary>
    /// The entry of the comparison picker and the token say the same words, "is not" for one value and "is none of" for several.
    /// </summary>
    [AvaloniaFact]
    public async Task ComparisonEntryAndTokenSayTheSameWordsByTheNumberOfValues()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");

            page.Edits.AddRequirement();
            var text = page.RequireFlow[page.RequireFlow.Count - 1];

            text.IsJustAdded = false;
            text.SetProperty("name");
            text.SetComparison(Comparison.IsNot);
            text.SetValues(_runAlone);

            // one value: "is not" on the entry and on the token
            text.OpenComparisonPicker(false);
            var entry = PickerEntries.OnlyWithKey(text.ComparisonPicker.Comparisons, nameof(Comparison.IsNot));

            Assert.Equal("is not", entry.Name);
            Assert.Equal("is not", text.ComparisonWord);

            // a second value typed in the list: the entry says "is none of" at once, and the token when the list is kept
            text.ComparisonPicker.AddRowCommand.Execute(null);
            text.ComparisonPicker.Rows[text.ComparisonPicker.Rows.Count - 1].Text = "Start";
            Assert.Equal("is none of", entry.Name);
            Assert.True(text.ComparisonPicker.CommitList());
            Assert.Equal("is none of", text.ComparisonWord);
            text.OpenComparisonPicker(false);
            Assert.Equal("is none of", PickerEntries.OnlyWithKey(text.ComparisonPicker.Comparisons, nameof(Comparison.IsNot)).Name);

            // choosing "is not" for a property that holds two values keeps both, under the same name
            text.SetComparison(Comparison.Is);
            text.SetValues(_runAndStart);
            text.SetComparison(Comparison.IsNot);
            Assert.Equal("is none of", text.ComparisonWord);
        }
    }

    /// <summary>
    /// Paths are added, refused with the reason when they are written wrong, saved, and removed again down to "every file".
    /// </summary>
    [AvaloniaFact]
    public async Task PathsAreAddedEditedAndSaved()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            host.Model.PathFiles = new FakeLanguageService { Tracked = new string[] { "src/Billing/A.cs", "src/Billing/B.cs", "src/Other/C.cs" } };
            var page = host.Open("TEAM001");

            Assert.IsType<EveryFileItem>(page.WithinFlow[0]);

            page.Edits.AddPath();
            var path = Assert.Single(page.Paths);

            path.Open();

            // a pattern the picker refuses keeps nothing, and says how to write it
            path.FieldText = "src\\Billing\\**";
            Assert.False(path.Commit());
            Assert.Equal("Write the path from the root of invoicing, with / between folders: src/Billing/**.", path.Problem);
            path.FieldText = "../x/**";
            Assert.Equal("A path stays inside invoicing, so .. cannot be part of it.", path.Problem);
            path.FieldText = "src/{A,B}.cs";
            Assert.Equal("Only *, ** and ? are wildcards here.", path.Problem);

            // a pattern that is kept says what it names
            path.FieldText = "src/Billing/**";
            Assert.Equal("2", path.MatchesCount);
            Assert.True(path.Commit());
            page.Edits.AddPath();
            var second = page.Paths[1];

            second.Open();
            second.FieldText = "src/Other/**";
            Assert.True(second.Commit());

            Assert.True(page.IsDirty);
            Assert.Equal("or", Assert.IsType<AddPathItem>(page.WithinFlow[page.WithinFlow.Count - 1]).Text);
            page.SaveCommand.Execute(null);
            Assert.Equal(_storedPaths, RuleWithId.In(host.StoredRules(), "TEAM001").Paths);

            // an empty field removes the path, and the last one brings back "every file"
            var first = page.Paths[0];

            first.Open();
            first.FieldText = " ";
            Assert.True(first.Commit());
            Assert.Single(page.Paths);
            page.Paths[0].RemoveCommand.Execute(null);
            Assert.IsType<EveryFileItem>(page.WithinFlow[0]);
            page.SaveCommand.Execute(null);
            Assert.Empty(RuleWithId.In(host.StoredRules(), "TEAM001").Paths);
        }
    }

    /// <summary>
    /// The message and the reason of a rule are saved without the spaces at their ends, and the reason is shown on an open finding
    /// of the rule.
    /// </summary>
    [AvaloniaFact]
    public async Task MessageAndReasonAreSavedAndShownOnAnOpenFinding()
    {
        var saved = (string)null;

        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM001");

            Assert.Equal("Uses the title: No braces around a single-line if", page.MessagePlaceholder);

            // spaces at either end are taken off, and a field of spaces is empty
            page.Message = "  Write the if on one line.  ";
            page.Why = "Short ifs read better.";
            Assert.True(page.IsDirty);
            page.SaveCommand.Execute(null);
            var rule = RuleWithId.In(host.StoredRules(), "TEAM001");

            Assert.Equal("Write the if on one line.", rule.Message);
            Assert.Equal("Short ifs read better.", rule.Why);

            page.Why = "   ";
            page.SaveCommand.Execute(null);
            Assert.Null(RuleWithId.In(host.StoredRules(), "TEAM001").Why);
            page.Why = "Short ifs read better.";
            page.SaveCommand.Execute(null);

            // a bar moved from the message to the reason is a change, though both texts joined read the same
            page.Message = "Use A|B";
            page.Why = "C";
            page.SaveCommand.Execute(null);
            page.Message = "Use A";
            page.Why = "B|C";
            Assert.True(page.IsDirty);
            Assert.True(page.SaveCommand.CanExecute(null));
            page.Message = "Write the if on one line.";
            page.Why = "Short ifs read better.";
            page.SaveCommand.Execute(null);
            saved = File.ReadAllText(host.SettingsPath);
        }

        using(var review = new ReviewHost(settings: saved))
        {
            var result = Samples.Result(new ResultSample
            {
                Outcome = ReviewOutcome.Blocked,
                Findings = new Finding[] { Samples.Finding(new FindingSample
                {
                    File = "a.cs",
                    Line = 3,
                    RuleId = "TEAM001",
                    Severity = Severity.Block,
                    Message = "Write the if on one line."
                }) },
                Coverage = new Coverage[] { Samples.Reviewed("a.cs") }
            });

            review.Review.Result = new FixedReviewResult(result).Answer;
            await review.RunAsync();
            var finding = Assert.Single(Assert.Single(review.Model.FileGroups).Findings);

            Assert.True(finding.HasWhy);
            Assert.Equal("Short ifs read better.", finding.WhyText);
        }
    }

    /// <summary>
    /// Requirements are added and removed, a new one dismissed with Esc goes again, and the last one cannot be removed.
    /// </summary>
    [AvaloniaFact]
    public async Task RequirementsAreAddedAndRemovedButNeverTheLast()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM002");

            var only = Assert.Single(page.RequireFlow);

            Assert.False(only.CanRemove);

            // a new requirement that is dismissed with Esc goes again
            page.Edits.AddRequirement();
            Assert.Equal(2, page.RequireFlow.Count);

            foreach(var condition in page.RequireFlow)
            {
                Assert.True(condition.CanRemove);
            }

            page.RequireFlow[1].PropertyPicker.Escape();
            Assert.Single(page.RequireFlow);
            Assert.False(only.CanRemove);

            page.Edits.AddRequirement();
            var added = page.RequireFlow[1];

            added.SetProperty("parameterCount");
            added.SetComparison(Comparison.AtMost);
            added.SetValues(_fiveAlone);
            Assert.Equal("is at most", added.ComparisonWord);
            Assert.IsType<AddRequirementItem>(page.RequireItems[page.RequireItems.Count - 1]);
            page.SaveCommand.Execute(null);
            var stored = RuleWithId.In(host.StoredRules(), "TEAM002");

            Assert.Equal(_twoRequirements, ConditionSentences.Of(stored.Require));

            // removing one leaves the other; the last one cannot be removed
            page.Edits.RemoveCondition(page.RequireFlow[0]);
            Assert.Single(page.RequireFlow);
            page.Edits.RemoveCondition(page.RequireFlow[0]);
            Assert.Single(page.RequireFlow);
            page.SaveCommand.Execute(null);
            Assert.Equal(_lastRequirement, ConditionSentences.Of(RuleWithId.In(host.StoredRules(), "TEAM002").Require));
        }
    }

    /// <summary>
    /// The comparison picker offers the comparisons that fit the type of the property, a range is written as one object with its
    /// two bounds, and conditions no code can meet are refused before they are saved.
    /// </summary>
    [AvaloniaFact]
    public async Task ComparisonPickerOffersWhatFitsAndARangeIsWrittenAsOneObject()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM002");

            page.Edits.AddRequirement();
            var number = page.RequireFlow[1];

            number.SetProperty("parameterCount");
            number.OpenComparisonPicker(false);

            Assert.Equal(_numberComparisons, KeysOf(number.ComparisonPicker.Comparisons));
            Assert.True(number.ComparisonPicker.ShowsField);

            page.Edits.AddRequirement();
            var text = page.RequireFlow[2];

            text.SetProperty("name");
            text.OpenComparisonPicker(false);
            Assert.Equal(_textComparisons, KeysOf(text.ComparisonPicker.Comparisons));
            Assert.Contains("a pattern", KindTextsOf(text.ComparisonPicker.Comparisons));

            // a yes or no property has one comparison, so its picker holds only the two values
            var flag = page.RequireFlow[0];

            flag.OpenComparisonPicker(false);
            Assert.False(flag.ComparisonPicker.ShowsComparisons);
            Assert.Equal(_flagValues, KeysOf(flag.ComparisonPicker.ValueEntries));

            // several values of "is not" read "is none of", and a value that is kept in a list is one entry per value
            text.SetComparison(Comparison.IsNot);
            text.SetValues(_runAndStart);
            Assert.Equal("is none of", text.ComparisonWord);
            text.SetValues(_runAlone);
            Assert.Equal("is not", text.ComparisonWord);
            text.SetComparison(Comparison.Matches);
            text.SetValues(_asyncPattern);
            Assert.Equal("matches", text.ComparisonWord);

            // a range is one token, written as one object with its two bounds and read back as one token; one no code can meet is refused
            number.MakeRange();
            number.SetValues(_oneAndFive);
            page.Edits.RemoveCondition(text);
            Assert.False(page.Reasons.HasInvalidCondition);
            page.SaveCommand.Execute(null);
            Assert.Contains("\"parameterCount\": { \"atLeast\": 1, \"atMost\": 5 }", File.ReadAllText(host.SettingsPath), StringComparison.Ordinal);
            number = page.RequireFlow[1];
            Assert.Equal(2, page.RequireFlow.Count);
            Assert.True(number.IsRange);
            Assert.Equal(_oneAndFive, number.Values);
            Assert.False(page.IsDirty);

            number.SetValues(_fiftyAndFive);
            Assert.True(page.Reasons.HasInvalidCondition);
            Assert.Contains("\"parameter count is between 50 and 5\" cannot be met: the lower end is above the upper end. Change either number to save the rule.", page.Reasons.InvalidText, StringComparison.Ordinal);
            Assert.True(number.ShowsInvalid);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Null(page.SaveTip);
            Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.Head.HeadLine);
            Assert.Equal("Require clause: \"parameter count is between 50 and 5\" cannot be met: the lower end is above the upper end. Change either number to save the rule.", page.Reasons.InvalidSpokenName);

            // two conditions on one property that a range cannot hold are refused on the page before they are saved
            number.SetComparison(Comparison.AtLeast);
            number.SetValues(_oneAlone);
            page.Edits.AddRequirement();
            var other = page.RequireFlow[2];

            other.SetProperty("parameterCount");
            other.SetComparison(Comparison.IsNot);
            other.SetValues(_threeAlone);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal("A clause can hold one condition per property, or \"is at least\" with \"is at most\" as a range. Join the other conditions on parameterCount into one, or move one to where.", page.Reasons.InvalidText);
        }
    }

    /// <summary>
    /// Leaving the comparison picker with Esc puts back the comparison and the value it opened with, and closing it any other way
    /// keeps the comparison chosen.
    /// </summary>
    [AvaloniaFact]
    public async Task EscapeInTheComparisonPickerPutsBackTheComparisonAndTheValue()
    {
        using(var host = new RulesHost())
        {
            await host.Loaded;
            var page = host.Open("TEAM002");

            page.Edits.AddRequirement();
            var number = page.RequireFlow[1];

            number.SetProperty("parameterCount");
            number.SetValues(_fiveAlone);

            // choosing a comparison and then leaving with Esc changes nothing
            number.OpenComparisonPicker(false);
            number.ComparisonPicker.ChooseComparisonCommand.Execute(PickerEntries.OnlyWithKey(number.ComparisonPicker.Comparisons, nameof(Comparison.AtMost)));

            Assert.Equal(Comparison.AtMost, number.Comparison);
            number.ComparisonPicker.Escape();
            Assert.Equal(Comparison.Is, number.Comparison);
            Assert.Equal(_fiveAlone, number.Values);
            Assert.False(number.ComparisonPicker.IsOpen);

            // closing it any other way keeps the comparison
            number.OpenComparisonPicker(false);
            number.ComparisonPicker.ChooseComparisonCommand.Execute(PickerEntries.OnlyWithKey(number.ComparisonPicker.Comparisons, nameof(Comparison.AtMost)));
            number.ComparisonPicker.Close();
            Assert.Equal(Comparison.AtMost, number.Comparison);
            Assert.Equal(_fiveAlone, number.Values);
        }
    }

    private static List<string> KeysOf(IEnumerable<PickerEntryViewModel> entries)
    {
        var keys = new List<string>();

        foreach(var entry in entries)
        {
            keys.Add(entry.Key);
        }

        return keys;
    }

    private static List<string> KindTextsOf(IEnumerable<PickerEntryViewModel> entries)
    {
        var kindTexts = new List<string>();

        foreach(var entry in entries)
        {
            kindTexts.Add(entry.KindText);
        }

        return kindTexts;
    }
}