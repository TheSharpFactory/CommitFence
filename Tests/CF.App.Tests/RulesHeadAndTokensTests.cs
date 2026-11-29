using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using CF.App.Rules.Page;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Rules;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The head of a rule's page in its three states, a range as one token, and how the tokens of a clause wrap.
/// </summary>
public sealed class RulesHeadAndTokensTests
{
    private static readonly string[] _oneAndFive = new string[] { "1", "5" };
    private static readonly string[] _oneAndNine = new string[] { "1", "9" };
    private static readonly string[] _boundsOfOneAndNine = new string[] { "parameterCount is at least 1", "parameterCount is at most 9" };
    private static readonly string[] _fiftyAndFive = new string[] { "50", "5" };
    private static readonly string[] _minusOneAndFive = new string[] { "-1", "5" };
    private static readonly string[] _minusOneAndNine = new string[] { "-1", "9" };
    private static readonly string[] _nineAlone = new string[] { "9" };
    private static readonly string[] _zeroAlone = new string[] { "0" };
    private static readonly string[] _valuesWithAnEmoji = new string[] { "A😀BC", "Other" };

    private static string RangeSettings { get; } = /*lang=json,strict*/ """
        {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Few parameters",
            "require":{"parameterCount":{"atLeast":1,"atMost":5}}}]}
        """;

    /// <summary>
    /// A range is one token on the page, read from one object with two bounds in the settings file and written back to it as one,
    /// and the page refuses ends that are reversed.
    /// </summary>
    [AvaloniaFact]
    public async Task ARangeIsOneTokenReadFromTheSettingsFileAndWrittenBackToIt()
    {
        using(var host = new RulesHost(RangeSettings))
        {
            await host.Loaded;
            var page = host.Open("R");

            // the file holds one object with two bounds; the page holds one token
            var range = Assert.Single(page.RequireFlow);

            Assert.True(range.IsRange);
            Assert.Equal("is at least", range.ComparisonWord);
            Assert.Equal(_oneAndFive, range.Values);
            Assert.False(page.IsDirty);

            // the number picker names it "is between", with two boxes; keeping them changes the token and the page writes the object again
            range.OpenComparisonPicker(false);
            Assert.Equal("is between", OnlyCurrent(range.ComparisonPicker.Comparisons).Name);
            Assert.True(range.ComparisonPicker.ShowsRange);
            range.ComparisonPicker.RangeHighText = "9";
            Assert.True(range.ComparisonPicker.CommitRange());
            Assert.True(page.IsDirty);
            page.SaveCommand.Execute(null);

            Assert.Contains("\"parameterCount\": { \"atLeast\": 1, \"atMost\": 9 }", File.ReadAllText(host.SettingsPath), StringComparison.Ordinal);
            Assert.False(page.IsDirty);
            Assert.True(Assert.Single(page.RequireFlow).IsRange);
            Assert.Equal(_boundsOfOneAndNine, ConditionSentences.Of(Assert.Single(host.StoredRules()).Require));

            // the ends cannot be reversed: the reason is given and nothing is kept
            var again = Assert.Single(page.RequireFlow);

            again.OpenComparisonPicker(false);
            again.ComparisonPicker.RangeLowText = "12";
            Assert.False(again.ComparisonPicker.CommitRange());
            Assert.Equal("The lower end must not be above the upper end.", again.ComparisonPicker.RefusalText);
            Assert.Equal(_oneAndNine, again.Values);
            again.ComparisonPicker.Escape();

            // a clause holds no third comparison on a property that has a range: its picker does not offer the property again
            page.Edits.AddRequirement();
            var added = page.RequireFlow[page.RequireFlow.Count - 1];

            added.OpenPropertyPicker(false);
            Assert.True(PickerEntries.OnlyWithKey(added.PropertyPicker.Items, "parameterCount").IsDisabled);
        }
    }

    /// <summary>
    /// A condition that does not fit in what is left of its line moves whole to the next one, and a condition wider than its line
    /// stays one row while its value shortens to fit.
    /// </summary>
    [AvaloniaFact]
    public void AConditionMovesWholeToTheNextRowAndNeverWrapsInsideItself()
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

        // step 2: a condition is one row: wider than its line, it does not wrap between its property and its comparison; the comparison is
        // offered what the property leaves, and the value inside it shortens to fit (see ValueShortening)
        var property = new Border { Width = 100, Height = 36 };
        var tail = new Border { Width = 350, Height = 36 };
        var condition = new ConditionFlow();

        condition.Children.Add(property);
        condition.Children.Add(tail);
        Lay(condition, 460);
        Assert.Equal(new Point(102, 0), tail.Bounds.Position);
        Lay(condition, 400);
        Assert.Equal(0, tail.Bounds.Y);
        Assert.Equal(298, tail.DesiredSize.Width);
        Assert.Equal(36, condition.DesiredSize.Height);
    }

    /// <summary>
    /// The tooltip of a hovered comparison stands above or below the whole condition, not only its comparison, and stays inside a
    /// window too short for either.
    /// </summary>
    /// <param name="top">How far below the top of the window the condition stands.</param>
    /// <param name="tipHeight">The height of the tooltip.</param>
    /// <param name="windowHeight">The height of the window.</param>
    /// <param name="above">Whether the tooltip is expected above the condition rather than below it.</param>
    [AvaloniaTheory]
    [InlineData(24, 72, 360, false)]
    [InlineData(72, 72, 360, false)]
    [InlineData(72, 24, 360, true)]
    [InlineData(48, 72, 185, true)]
    [InlineData(20, 72, 185, false)]
    [InlineData(20, 400, 185, false)]
    public async Task HoveredComparisonTooltipFitsAgainstTheWholeCondition(int top, int tipHeight, int windowHeight, bool above)
    {
        using(var rules = new RulesHost(RangeSettings))
        {
            await rules.Loaded;

            var model = Assert.Single(rules.Open("R").RequireFlow);
            var condition = new ConditionPiece { DataContext = model, Margin = new Thickness(16, top, 16, 0), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            var button = condition.FindControl<Button>("ComparisonButton");

            // Give the comparison a second row while keeping the real token and hover behavior.
            button.Margin = new Thickness(0, 80, 0, 0);
            var tip = new ToolTip { Content = new Border { Width = 180, Height = tipHeight } };

            ToolTip.SetTip(button, tip);
            ToolTip.SetShowDelay(button, 0);

            using(var host = new ViewHost(new Window
            {
                Content = new ScrollViewer { Content = condition },
                RequestedThemeVariant = ThemeVariant.Dark,
                Width = 500,
                Height = windowHeight
            }))
            {
                var pointer = button.TranslatePoint(new Rect(button.Bounds.Size).Center, host.Window);

                Assert.NotNull(pointer);
                host.Window.MouseMove(pointer.Value, RawInputModifiers.None);
                host.Pump();

                Assert.True(ToolTip.GetIsOpen(button));
                var tipTop = tip.PointToScreen(default).Y;
                var tipBottom = tip.PointToScreen(new Point(0, tip.Bounds.Height)).Y;
                var conditionTop = condition.PointToScreen(default).Y;
                var conditionBottom = condition.PointToScreen(new Point(0, condition.Bounds.Height)).Y;

                if(tipHeight > windowHeight)
                {
                    Assert.InRange(tip.Bounds.Height, 1, host.Window.Bounds.Height - 16);
                    Assert.True(tipTop >= host.Window.PointToScreen(default).Y);
                    Assert.True(tipBottom <= host.Window.PointToScreen(new Point(0, host.Window.Bounds.Height)).Y);
                    return;
                }

                if(windowHeight < 200)
                {
                    if(above)
                    {
                        Assert.Equal(host.Window.PointToScreen(new Point(0, 8)).Y, tipTop);
                    }
                    else
                    {
                        Assert.Equal(host.Window.PointToScreen(new Point(0, host.Window.Bounds.Height - 8)).Y, tipBottom);
                    }

                    return;
                }

                if(above)
                {
                    Assert.True(tipBottom <= conditionTop, $"The tooltip ends at {tipBottom} but the condition starts at {conditionTop}.");
                }
                else
                {
                    Assert.True(tipTop >= conditionBottom, $"The tooltip starts at {tipTop} but the condition ends at {conditionBottom}.");
                }
            }
        }
    }

    /// <summary>
    /// A tooltip with a very long text wraps it and scrolls inside the window, never past its edges.
    /// </summary>
    [AvaloniaFact]
    public void LongTooltipTextWrapsInsideTheWindow()
    {
        var button = new Button { Content = "Path" };

        using(var host = new ViewHost(button, 320, 185))
        {
            var text = new string('x', 2000);

            TipPlacement.SetAvoidsHead(button, true);
            ToolTip.SetTip(button, text);
            ToolTip.SetIsOpen(button, true);
            host.Pump();

            var tip = Assert.IsType<ToolTip>(ToolTip.GetTip(button));
            var viewport = Assert.IsType<ScrollViewer>(tip.Content);
            var wrapped = Assert.IsType<TextBlock>(viewport.Content);

            Assert.Equal(text, wrapped.Text);
            Assert.True(viewport.Extent.Height > viewport.Viewport.Height);
            Assert.InRange(tip.Bounds.Width, 1, host.Window.Bounds.Width - 16);
            Assert.InRange(tip.Bounds.Height, 1, host.Window.Bounds.Height - 16);
            Assert.True(tip.PointToScreen(default).X >= host.Window.PointToScreen(default).X);
            Assert.True(tip.PointToScreen(new Point(tip.Bounds.Width, 0)).X <= host.Window.PointToScreen(new Point(host.Window.Bounds.Width, 0)).X);
        }
    }

    /// <summary>
    /// A value is never cut inside one text element: an emoji or a letter with its accent stays whole on either side of the cut.
    /// </summary>
    [Fact]
    public void ShorteningKeepsWholeTextElementsAtBothEndsOfACut()
    {
        Assert.Equal(new ShownValue("A…", 1), ValueShortening.Shorten(new ShortenRequest
        {
            Values = _valuesWithAnEmoji,
            IsList = true,
            Room = 5,
            Measure = OneWidePerCharacter,
            MoreWidth = BadgeOfTwo
        }));
        Assert.Equal("A…Z", ValueShortening.CutMiddle("A😀/folder/😀Z", 4, OneWidePerCharacter));
        Assert.Equal("A…", ValueShortening.CutEnd("Ae\u0301BC", 3, OneWidePerCharacter));
        Assert.Equal("abc/\u0301…file", ValueShortening.CutMiddle("abc/\u0301middle/file", 10, OneWidePerCharacter));
    }

    /// <summary>
    /// A value too long for its row is shortened, a list to its first value and a count of the rest, a path in its middle and a
    /// name at its end, while its whole text stays as it was.
    /// </summary>
    [Fact]
    public void AValueTooLongForItsRowIsShortenedAndItsWholeTextIsKept()
    {
        var names = new List<string> { "DisposeAsync", "StartAsync" };

        // it fits: nothing is cut
        Assert.Equal(new ShownValue("DisposeAsync, StartAsync", 0), ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 240,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        }));

        // a list that does not fit keeps its first value and counts the rest; the whole text stays the whole list
        var list = ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 170,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        });

        Assert.Equal(new ShownValue("DisposeAsync", 1), list);
        Assert.Equal("DisposeAsync, StartAsync", ValueShortening.Whole(names, true));

        // a first value that does not fit either is cut at its end
        var cut = ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 120,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        });

        Assert.Equal(1, cut.More);
        Assert.Contains("…", cut.Text, StringComparison.Ordinal);
        Assert.True(TenWidePerCharacter(cut.Text) <= 120 - 40);

        // a path keeps its first folder and its last name
        var path = @"C:\invoicing\src\Payments\Refunds\Payments";

        Assert.Equal(@"C:\invoicing\…\Payments", ValueShortening.CutMiddle(path, 240, TenWidePerCharacter));
        Assert.Equal(path, ValueShortening.Whole(new string[] { path }, false));

        // a name with no separator keeps its start and its end
        var name = ValueShortening.CutMiddle("AVeryLongMethodNameAsync", 100, TenWidePerCharacter);

        Assert.True(TenWidePerCharacter(name) <= 100);
        Assert.StartsWith("AVer", name, StringComparison.Ordinal);
        Assert.EndsWith("ync", name, StringComparison.Ordinal);
    }

    /// <summary>
    /// A list token shows its first value whole when it fits beside the count of the rest, and cuts only a first value too wide
    /// for its room.
    /// </summary>
    [Fact]
    public void AListTokenShowsItsFirstValueWholeAndCutsOnlyAFirstValueTooWideForItsRoom()
    {
        // "internal" and the badge fit, the whole list does not: the first value is whole, never "in…l"
        var access = new List<string> { "internal", "private" };

        Assert.Equal(new ShownValue("internal", 1), ValueShortening.Shorten(new ShortenRequest
        {
            Values = access,
            IsList = true,
            Room = 120,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        }));

        // only a first value too wide for the room is cut: a name at its end, a path in the middle with its first folder and last name
        var names = new List<string> { "DisposeAsync", "StartAsync" };

        Assert.Equal(new ShownValue("Dispo…", 1), ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 100,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        }));

        var paths = new List<string> { @"C:\invoicing\src\Payments\Refunds", @"C:\invoicing\src\Billing" };

        Assert.Equal(new ShownValue(@"C:\invoicing\…\Refunds", 1), ValueShortening.Shorten(new ShortenRequest
        {
            Values = paths,
            IsList = true,
            Room = 270,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        }));
    }

    /// <summary>
    /// Shortening never makes a value longer than it was, and never leaves it, with the count of the rest, wider than its room.
    /// </summary>
    [Fact]
    public void ShorteningNeverLengthensAValueOrLeavesItWiderThanItsRoom()
    {
        // one character of room: a short name becomes an ellipsis alone, never longer than itself
        Assert.Equal("…", ValueShortening.CutMiddle("ab", 10, TenWidePerCharacter));
        Assert.True(ValueShortening.CutMiddle("abcdef", 30, TenWidePerCharacter).Length <= 6);

        // the list's first value and its "+N" are fitted together; when the badge alone leaves no room, an ellipsis stands alone
        var names = new List<string> { "DisposeAsync", "StartAsync" };

        Assert.Equal(new ShownValue("…", 0), ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 30,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        }));

        var fitted = ValueShortening.Shorten(new ShortenRequest
        {
            Values = names,
            IsList = true,
            Room = 100,
            Measure = TenWidePerCharacter,
            MoreWidth = BadgeOfForty
        });

        Assert.Equal(1, fitted.More);
        Assert.True(TenWidePerCharacter(fitted.Text) + BadgeOfForty(1) <= 100);
    }

    /// <summary>
    /// A refusal that belongs to one clause stays at that clause while the head says only that the page is unsaved, and the head
    /// always has a line to say.
    /// </summary>
    [AvaloniaFact]
    public async Task LocalRefusalsStayAtTheirClauseWhileTheHeadSaysUnsaved()
    {
        using(var host = new RulesHost(RangeSettings))
        {
            await host.Loaded;
            var page = host.Open("R");
            var seen = new List<string>();

            // saved: both buttons are off
            seen.Add(page.Head.HeadLine);

            Assert.True(page.Head.IsSavedState);
            Assert.Equal("Saved", page.Head.SaveStateWord);
            Assert.Equal("Kept in commitfence.json.", page.Head.HeadLine);
            Assert.False(page.Head.IsUnsaved);
            Assert.False(page.SaveCommand.CanExecute(null));

            // a path being typed counts, and one the page would refuse cannot be saved: the state says so, Save is off, and the line names the field
            page.Edits.AddPath();
            var path = page.Paths[0];

            path.Open();
            Assert.True(page.Head.IsSavedState);
            path.FieldText = "C:\\invoicing\\src";
            Assert.Equal(SaveStateKind.Unsaved, page.Head.SaveState);
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            Assert.True(page.Head.IsUnsaved);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.Head.HeadLine);
            Assert.Empty(page.Head.SaveBlockerText);
            Assert.StartsWith("Write the path from the root of ", path.Problem, StringComparison.Ordinal);
            seen.Add(page.Head.HeadLine);
            path.FieldText = "src/Billing";
            Assert.Equal(SaveStateKind.Unsaved, page.Head.SaveState);
            Assert.True(page.SaveCommand.CanExecute(null));
            path.Cancel();
            Assert.True(page.Head.IsSavedState);

            // an edit of the title is unsaved while Save works; with no title it cannot be saved, and the line says what to do
            page.Title = "Fewer parameters";
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.Head.HeadLine);
            Assert.True(page.SaveCommand.CanExecute(null));
            page.Title = string.Empty;
            Assert.Equal("Cannot save", page.Head.SaveStateWord);
            Assert.Equal("Cannot save: the rule needs a title.", page.Head.HeadLine);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Null(page.Head.SaveBlockerTarget);
            page.Title = "Fewer parameters";

            // the range no method can meet: the line names the clause and the reason, and following it goes to the token
            var range = page.RequireFlow[0];

            range.SetValues(_fiftyAndFive);
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.Head.HeadLine);
            Assert.Equal("\"parameter count is between 50 and 5\" cannot be met: the lower end is above the upper end. Change either number to save the rule.", page.Reasons.RequireReason);
            Assert.Null(page.Reasons.WhereReason);
            Assert.False(page.Head.HeadLineIsBad);
            Assert.True(page.Head.IsUnsaved);
            Assert.Same(range, page.Head.SaveBlockerTarget);
            seen.Add(page.Head.HeadLine);

            // discarding goes back to saved
            page.DiscardCommand.Execute(null);
            Assert.True(page.Head.IsSavedState);
            seen.Add(page.Head.HeadLine);
            Assert.False(HasEmptyLine(seen));
        }
    }

    /// <summary>
    /// A range keeps the ends the file holds until a person changes one, and the head says whether what its picker holds can be
    /// saved.
    /// </summary>
    [AvaloniaFact]
    public async Task ARangeKeepsItsStoredEndsAndTheHeadSaysWhatItsPickerHolds()
    {
        var signed = /*lang=json,strict*/ """
            {"rules":[{"id":"R","language":"csharp","for":"method","severity":"warn","title":"Few parameters",
                "require":{"parameterCount":{"atLeast":-1,"atMost":5}}}]}
            """;

        using(var host = new RulesHost(signed))
        {
            await host.Loaded;
            var page = host.Open("R");

            var range = Assert.Single(page.RequireFlow);

            // opening the picker and dismissing it leaves a signed end as the file holds it, and the page is still saved
            range.OpenComparisonPicker(false);
            Assert.Equal("-1", range.ComparisonPicker.RangeLowText);
            Assert.True(page.Head.IsSavedState);
            range.ComparisonPicker.Close();
            Assert.Equal(_minusOneAndFive, range.Values);
            Assert.True(page.Head.IsSavedState);

            // an end typed in the picker is unsaved while the picker holds it and Save works; one that is no number cannot be saved and Save is off
            range.OpenComparisonPicker(false);
            range.ComparisonPicker.RangeHighText = "9";
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            Assert.True(page.SaveCommand.CanExecute(null));
            range.ComparisonPicker.RangeHighText = "-";
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            Assert.Equal("Changed since it was saved. Save writes it to commitfence.json.", page.Head.HeadLine);
            Assert.Empty(page.Head.SaveBlockerText);
            Assert.Equal("Type a number.", range.ComparisonPicker.PendingProblem);
            Assert.False(page.SaveCommand.CanExecute(null));
            Assert.Same(range, page.Head.SaveBlockerTarget);
            range.ComparisonPicker.RangeHighText = "9";
            page.SaveCommand.Execute(null);
            Assert.Equal(_minusOneAndNine, range.Values);
            Assert.True(page.Head.IsSavedState);

            // the setup writing the file switches Save off, and the word says so instead of "Unsaved"
            page.Title = "Fewer parameters";
            Assert.Equal("Unsaved", page.Head.SaveStateWord);
            page.IsSetupWriting = true;
            Assert.Equal("Cannot save", page.Head.SaveStateWord);
            Assert.False(page.SaveCommand.CanExecute(null));
            page.IsSetupWriting = false;
            Assert.Equal("Unsaved", page.Head.SaveStateWord);

            // a range made one-sided keeps the end its comparison is about: the upper for "at most", the lower for "at least"
            range.SetComparison(Comparison.AtMost);
            Assert.Equal(_nineAlone, range.Values);
            range.MakeRange();
            range.SetComparison(Comparison.AtLeast);
            Assert.Equal(_zeroAlone, range.Values);
        }
    }

    private static void Lay(Control control, double width)
    {
        control.Measure(new Size(width, double.PositiveInfinity));
        control.Arrange(new Rect(0, 0, width, control.DesiredSize.Height));
    }

    private static PickerEntryViewModel OnlyCurrent(IEnumerable<PickerEntryViewModel> entries)
    {
        var current = new List<PickerEntryViewModel>();

        foreach(var entry in entries)
        {
            if(entry.IsCurrent)
                current.Add(entry);
        }

        return Assert.Single(current);
    }

    private static bool HasEmptyLine(List<string> lines)
    {
        foreach(var line in lines)
        {
            if(line.Length == 0)
                return true;
        }

        return false;
    }

    // a measure where every character is 1 wide
    private static double OneWidePerCharacter(string text)
    {
        return text.Length;
    }

    // the box of "+N" with its gap is 2
    private static double BadgeOfTwo(int count)
    {
        return 2;
    }

    // a measure where every character is 10 wide
    private static double TenWidePerCharacter(string text)
    {
        return text.Length * 10;
    }

    // the box of "+N" with its gap is 40
    private static double BadgeOfForty(int count)
    {
        return 40;
    }
}