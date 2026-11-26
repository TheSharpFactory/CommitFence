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

        // unsaved: a path being typed counts, even one the page would refuse
        page.AddPath();
        var path = page.Paths[0];
        path.Open();
        Assert.True(page.IsSavedState);
        path.FieldText = "C:\\invoicing\\src";
        Assert.Equal(SaveStateKind.Unsaved, page.SaveState);
        Assert.True(page.IsUnsaved);
        seen.Add(page.HeadLine);
        path.Cancel();
        Assert.True(page.IsSavedState);

        // unsaved: an edit of the title, and one that cannot be saved yet says what to do
        page.Title = "Fewer parameters";
        Assert.Equal("Unsaved", page.SaveStateWord);
        Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.HeadLine);
        Assert.True(page.SaveCommand.CanExecute(null));
        page.Title = string.Empty;
        Assert.Equal("Unsaved", page.SaveStateWord);
        Assert.Equal("Name the rule to save it.", page.HeadLine);
        Assert.False(page.SaveCommand.CanExecute(null));
        page.Title = "Fewer parameters";

        // cannot save: the range no method can meet, in the line under the title and in the word of the state
        var range = page.RequireFlow[0];
        range.SetValues(["50", "5"]);
        Assert.Equal("Cannot save", page.SaveStateWord);
        Assert.Equal("Fix the sentence to save it: the parameter count requirement cannot be met.", page.HeadLine);
        Assert.True(page.HeadLineIsBad);
        Assert.True(page.IsUnsaved);
        seen.Add(page.HeadLine);

        // discarding goes back to saved
        page.DiscardCommand.Execute(null);
        Assert.True(page.IsSavedState);
        seen.Add(page.HeadLine);
        Assert.DoesNotContain(seen, line => line.Length == 0);
    }

    private static void Lay(Control control, double width)
    {
        control.Measure(new Size(width, double.PositiveInfinity));
        control.Arrange(new Rect(0, 0, width, control.DesiredSize.Height));
    }
}
