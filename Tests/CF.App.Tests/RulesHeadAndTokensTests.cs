using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The head of a rule's page in its three states, a range as one token, and how the tokens of a clause wrap.
/// </summary>
public sealed class RulesHeadAndTokensTests
{
    private const string _rangeSettings = """
        {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Few parameters",
            "require":{"parameterCount":{"atLeast":1,"atMost":5}}}]}
        """;

    [AvaloniaFact]
    public async Task ARangeIsOneTokenReadFromTheSettingsFileAndWrittenBackToIt()
    {
        using var host = new RulesHost(_rangeSettings);
        await host.Loaded;
        var page = host.Open("R");

        // the file holds one object with two bounds; the page holds one token
        var range = Assert.Single(page.RequireFlow);
        Assert.True(range.IsRange);
        Assert.Equal("is at least", range.ComparisonWord);
        Assert.Equal(["1", "5"], range.Values);
        Assert.False(page.IsDirty);

        // the number picker names it "is between", with two boxes; keeping them changes the token and the page writes the object again
        range.OpenComparisonPicker(false);
        Assert.Equal("is between", range.ComparisonPicker.Comparisons.Single(entry => entry.IsCurrent).Name);
        Assert.True(range.ComparisonPicker.ShowsRange);
        range.ComparisonPicker.RangeHighText = "9";
        Assert.True(range.ComparisonPicker.CommitRange());
        Assert.True(page.IsDirty);
        page.SaveCommand.Execute(null);

        Assert.Contains("\"parameterCount\": { \"atLeast\": 1, \"atMost\": 9 }", File.ReadAllText(host.SettingsPath), StringComparison.Ordinal);
        Assert.False(page.IsDirty);
        Assert.True(Assert.Single(page.RequireFlow).IsRange);
        Assert.Equal(["parameterCount is at least 1", "parameterCount is at most 9"], host.StoredRules().Single().Require.Select(RuleSentence.Condition));

        // the ends cannot be reversed: the reason is given and nothing is kept
        var again = Assert.Single(page.RequireFlow);
        again.OpenComparisonPicker(false);
        again.ComparisonPicker.RangeLowText = "12";
        Assert.False(again.ComparisonPicker.CommitRange());
        Assert.Equal("The lower end must not be above the upper end.", again.ComparisonPicker.RefusalText);
        Assert.Equal(["1", "9"], again.Values);
        again.ComparisonPicker.Escape();

        // a clause holds no third comparison on a property that has a range: its picker does not offer the property again
        page.AddRequirement();
        var added = page.RequireFlow[^1];
        added.OpenPropertyPicker(false);
        Assert.True(added.PropertyPicker.Items.OfType<PickerEntryViewModel>().Single(entry => entry.Key == "parameterCount").IsDisabled);
    }

    [AvaloniaFact]
    public void AConditionMovesWholeBeforeItBreaksAndOnlyOneTokenBreaksInside()
    {
        // step 1: a condition that does not fit in what is left of its line moves whole to the next line
        var flow = new TokenFlow { ItemSpacing = 8, LineSpacing = 8 };
        var first = new Border { Width = 300, Height = 36 };
        var second = new Border { Width = 300, Height = 36 };
        flow.Children.Add(first);
        flow.Children.Add(second);
        Lay(flow, 400);
        Assert.Equal(new Point(0, 0), first.Bounds.Position);
        Assert.Equal(new Point(0, 44), second.Bounds.Position);

        // step 2: a condition wider than a whole line wraps between its property and its comparison, and the comparison keeps its width
        var property = new Border { Width = 100, Height = 36 };
        var tail = new Border { Width = 350, Height = 36 };
        var condition = new ConditionFlow();
        condition.Children.Add(property);
        condition.Children.Add(tail);
        Lay(condition, 460);
        Assert.Equal(new Point(102, 0), tail.Bounds.Position);
        Lay(condition, 400);
        Assert.Equal(new Point(0, 44), tail.Bounds.Position);
        Assert.Equal(350, tail.Bounds.Width);

        // step 3: only a single token wider than a whole line breaks, and between its values
        var words = new TextBlock { Text = "is none of" };
        var values = new TextBlock { Text = "DisposeAsync, StartAsync, StopAsync, ResetAsync", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var token = new WordsAndValues();
        token.Children.Add(words);
        token.Children.Add(values);
        Lay(token, 2000);
        var oneLine = token.DesiredSize.Height;
        Lay(token, 200);
        Assert.True(token.DesiredSize.Height > 2 * oneLine - 1);
        Assert.True(token.DesiredSize.Width <= 200);
    }

    [AvaloniaFact]
    public async Task TheHeadSaysSavedUnsavedOrCannotSaveAndTheLineUnderTheTitleIsNeverEmpty()
    {
        using var host = new RulesHost(_rangeSettings);
        await host.Loaded;
        var page = host.Open("R");
        var seen = new List<string>();

        // saved: both buttons are off
        seen.Add(page.HeadLine);
        Assert.True(page.IsSavedState);
        Assert.Equal("Saved", page.SaveStateWord);
        Assert.Equal("Kept in commitfence.json.", page.HeadLine);
        Assert.False(page.IsUnsaved);
        Assert.False(page.SaveCommand.CanExecute(null));

        // a path being typed counts, and one the page would refuse cannot be saved: the state says so, Save is off, and the line names the field
        page.AddPath();
        var path = page.Paths[0];
        path.Open();
        Assert.True(page.IsSavedState);
        path.FieldText = "C:\\invoicing\\src";
        Assert.Equal(SaveStateKind.CannotSave, page.SaveState);
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.True(page.IsUnsaved);
        Assert.False(page.SaveCommand.CanExecute(null));
        Assert.StartsWith("Path C:\\invoicing\\src: Write the path from the root of ", page.HeadLine, StringComparison.Ordinal);
        Assert.Equal(page.HeadLine, page.SaveBlockerText);
        seen.Add(page.HeadLine);
        path.FieldText = "src/Billing";
        Assert.Equal(SaveStateKind.Unsaved, page.SaveState);
        Assert.True(page.SaveCommand.CanExecute(null));
        path.Cancel();
        Assert.True(page.IsSavedState);

        // an edit of the title is unsaved while Save works; with no title it cannot be saved, and the line says what to do
        page.Title = "Fewer parameters";
        Assert.Equal("Unsaved", page.SaveStateWord);
        Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.HeadLine);
        Assert.True(page.SaveCommand.CanExecute(null));
        page.Title = string.Empty;
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.Equal("Name the rule to save it.", page.HeadLine);
        Assert.False(page.SaveCommand.CanExecute(null));
        Assert.Null(page.SaveBlockerTarget);
        page.Title = "Fewer parameters";

        // the range no method can meet: the line names the clause and the reason, and following it goes to the token
        var range = page.RequireFlow[0];
        range.SetValues(["50", "5"]);
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.Equal("Require clause: No method has at least 50 parameters and at most 5, so every method in these files would break the rule.", page.HeadLine);
        Assert.True(page.HeadLineIsBad);
        Assert.True(page.IsUnsaved);
        Assert.Same(range, page.SaveBlockerTarget);
        seen.Add(page.HeadLine);

        // discarding goes back to saved
        page.DiscardCommand.Execute(null);
        Assert.True(page.IsSavedState);
        seen.Add(page.HeadLine);
        Assert.DoesNotContain(seen, line => line.Length == 0);
    }

    [AvaloniaFact]
    public async Task ARangeKeepsItsStoredEndsAndTheHeadSaysWhatItsPickerHolds()
    {
        const string signed = """
            {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Few parameters",
                "require":{"parameterCount":{"atLeast":-1,"atMost":5}}}]}
            """;
        using var host = new RulesHost(signed);
        await host.Loaded;
        var page = host.Open("R");
        var range = Assert.Single(page.RequireFlow);

        // opening the picker and dismissing it leaves a signed end as the file holds it, and the page is still saved
        range.OpenComparisonPicker(false);
        Assert.Equal("-1", range.ComparisonPicker.RangeLowText);
        Assert.True(page.IsSavedState);
        range.ComparisonPicker.Close();
        Assert.Equal(["-1", "5"], range.Values);
        Assert.True(page.IsSavedState);

        // an end typed in the picker is unsaved while the picker holds it and Save works; one that is no number cannot be saved and Save is off
        range.OpenComparisonPicker(false);
        range.ComparisonPicker.RangeHighText = "9";
        Assert.Equal("Unsaved", page.SaveStateWord);
        Assert.True(page.SaveCommand.CanExecute(null));
        range.ComparisonPicker.RangeHighText = "-";
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.Equal("Range of parameter count: Type a number.", page.HeadLine);
        Assert.False(page.SaveCommand.CanExecute(null));
        Assert.Same(range, page.SaveBlockerTarget);
        range.ComparisonPicker.RangeHighText = "9";
        page.SaveCommand.Execute(null);
        Assert.Equal(["-1", "9"], range.Values);
        Assert.True(page.IsSavedState);

        // the setup writing the file switches Save off, and the word says so instead of "Unsaved"
        page.Title = "Fewer parameters";
        Assert.Equal("Unsaved", page.SaveStateWord);
        page.IsSetupWriting = true;
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.False(page.SaveCommand.CanExecute(null));
        page.IsSetupWriting = false;
        Assert.Equal("Unsaved", page.SaveStateWord);

        // a range made one-sided keeps the end its comparison is about: the upper for "at most", the lower for "at least"
        range.SetComparison(Comparison.AtMost);
        Assert.Equal(["9"], range.Values);
        range.MakeRange();
        range.SetComparison(Comparison.AtLeast);
        Assert.Equal(["0"], range.Values);
    }

    private static void Lay(Control control, double width)
    {
        control.Measure(new Size(width, double.PositiveInfinity));
        control.Arrange(new Rect(0, 0, width, control.DesiredSize.Height));
    }
}
