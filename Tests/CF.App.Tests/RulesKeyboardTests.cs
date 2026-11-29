using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Rules;
using CF.App.Tests.Support.Screens;
using CF.Core.Rules;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// A person who uses only the keyboard, in a window narrow enough for one pane: the list, a switch, a rule's page, the box of Try it,
/// and the way back.
/// </summary>
public sealed class RulesKeyboardTests
{
    private static readonly string[] _publicAlone = new string[] { "public" };
    private static readonly string[] _fiftyAndForty = new string[] { "50", "40" };

    /// <summary>
    /// With the keyboard alone a person can turn a rule off from its row, open its page, edit and save its title, leave the box of
    /// Try it, and go back to the list.
    /// </summary>
    [AvaloniaFact]
    public async Task KeyboardUserCanEditAndLeaveTheRulePage()
    {
        using(var shell = new ShellHost())
        {
            var model = shell.Model.Rules;

            await Signals.FileRulesArrived(model);
            var settingsPath = Path.Combine(shell.RepositoryPath, "commitfence.json");

            using(var window = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 900, Height = 900 }))
            {
                var view = window.Find<RulesView>(AnyControl.Matches);

                Assert.True(model.IsOnePane);

                // into the list, on a row that is named for a screen reader
                var row = FirstTeamRow(model, "TEAM002");

                model.SelectedItem = row;
                view.Rows.FocusEntry(NavigationMethod.Directional);
                window.Pump();
                Assert.False(model.ShowsPage);
                Assert.StartsWith("TEAM002, Methods are documented", NameOfRow(window, row), StringComparison.Ordinal);
                Assert.Contains(" On.", NameOfRow(window, row), StringComparison.Ordinal);

                // Right goes from the row to its effect and to its switch; Space turns the rule off
                window.Press(PhysicalKey.ArrowRight);
                window.Press(PhysicalKey.ArrowRight);
                Assert.Equal(RowPart.Switch, row.Part);
                window.Press(PhysicalKey.Space);
                Assert.False(RuleWithId.In(shell.Rules.ListRules(settingsPath), "TEAM002").Enabled);
                Assert.False(row.IsOn);
                Assert.Contains(" Off.", NameOfRow(window, row), StringComparison.Ordinal);
                var toggle = window.Find<ToggleButton>(new ControlShowingData(row).Matches);

                Assert.Equal("TEAM002, Methods are documented", AutomationProperties.GetName(toggle));
                Assert.False(toggle.IsChecked);
                window.Press(PhysicalKey.ArrowLeft);
                window.Press(PhysicalKey.ArrowLeft);
                Assert.Equal(RowPart.Row, row.Part);

                // Enter opens the page over the list, and F2 puts the keyboard in the title
                window.Press(PhysicalKey.Enter);
                var page = model.CurrentPage;

                Assert.True(model.ShowsPage);
                Assert.Equal("TEAM002", page.Id);
                var title = window.Find<TextBox>(new VisibleControlWithName("TitleBox").Matches);

                Assert.Equal("Title of the rule", AutomationProperties.GetName(title));
                var artifact = window.Find<Button>(new VisibleControlWithName("ArtifactButton").Matches);

                artifact.Focus(NavigationMethod.Tab);
                window.Pump();
                window.Press(PhysicalKey.F2);
                Assert.True(window.HasFocusWithin(title));

                // typing makes an edit, which is announced as a live region, and Ctrl+S writes it
                window.Type(" (checked)");
                Assert.True(page.IsDirty);
                Assert.Contains("(checked)", page.Title, StringComparison.Ordinal);
                var unsaved = window.Find<Control>(new VisibleControlNamed("Unsaved changes").Matches);

                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(unsaved));
                window.Press(PhysicalKey.S, RawInputModifiers.Control);
                Assert.False(page.IsDirty);
                Assert.Equal(page.Title, RuleWithId.In(shell.Rules.ListRules(settingsPath), "TEAM002").Title);
                Assert.NotNull(window.Find<Control>(new VisibleControlNamed("Saved").Matches));

                // in the box of Try it Tab is four spaces, and Escape then Tab leaves it
                var tryIt = window.Find<TryItView>(ShownControl.Matches);

                tryIt.FocusCode();
                window.Pump();
                window.Press(PhysicalKey.Tab);
                Assert.Equal("    ", tryIt.Editor.Document.Text);
                window.Press(PhysicalKey.Escape);
                window.Press(PhysicalKey.Tab);
                Assert.False(window.HasFocusWithin(tryIt.Editor));
                Assert.Equal("    ", tryIt.Editor.Document.Text);
                Assert.True(model.ShowsPage);

                // Escape from the page is the way back to the list, with the keyboard on it
                window.Press(PhysicalKey.Escape);
                Assert.False(model.ShowsPage);
                Assert.True(window.HasFocusWithin(view.Rows));
            }
        }
    }

    /// <summary>
    /// Escape closes each picker and leaves the keyboard on the token that opened it, every remove button names what it removes,
    /// and the refusal of a clause is a live region that names its clause.
    /// </summary>
    [AvaloniaFact]
    public async Task EscapeClosesAPickerAndPutsTheKeyboardBackOnItsTokenAndEveryRemoveButtonNamesWhatItRemoves()
    {
        var rule = /*lang=json,strict*/ """{"rules":[{"id":"TEAM005","language":"csharp","for":"method","severity":"block","title":"Short methods","paths":["src/Billing/**"],"where":{"declaredAccess":"public","lines":{"atMost":40}},"require":{"documentationPresent":true}}]}""";

        using(var shell = new ShellHost(new ShellHostParts { Settings = rule }))
        {
            await Signals.FileRulesArrived(shell.Model.Rules);

            using(var window = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                shell.Model.ShowRules();
                window.Pump();
                shell.Model.Rules.SelectedItem = OnlyTeamRow(shell.Model.Rules);
                window.Pump();
                var page = shell.Model.Rules.CurrentPage;

                // each × says what it removes
                Assert.Equal("Remove the path src/Billing/**", page.Paths[0].RemoveSpokenName);
                var where = page.WhereFlow.OfType<ConditionViewModel>().ToList();

                Assert.Equal("Remove the condition lines is at most 40", where[1].RemoveSpokenName);

                // a clause's own refusal is a live region that names its clause
                where[1].SetProperty("declaredAccess");
                where[1].SetComparison(Comparison.IsNot);
                where[1].SetValues(_publicAlone);
                window.Pump();
                var refusal = window.Find<Grid>(new VisibleControlNameStartingWith("Where clause: No method can have").Matches);

                Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(refusal));
                page.DiscardCommand.Execute(null);
                window.Pump();
                where = page.WhereFlow.OfType<ConditionViewModel>().ToList();

                // Escape in each picker closes it and the keyboard stands on the token that opened it
                var path = window.Find<Button>(new VisibleControlWithName("PathButton").Matches);

                path.Command.Execute(null);
                window.Pump();
                Assert.True(page.Paths[0].IsOpen);
                window.Press(PhysicalKey.Escape);
                Assert.False(page.Paths[0].IsOpen);
                Assert.True(path.IsFocused);

                var comparison = window.Find<Button>(new VisibleControlWithName("ComparisonButton").Matches);

                comparison.Command.Execute(null);
                window.Pump();
                Assert.True(where[0].ComparisonPicker.IsOpen);
                window.Press(PhysicalKey.Escape);
                Assert.False(where[0].ComparisonPicker.IsOpen);
                Assert.True(comparison.IsFocused);

                var property = window.Find<Button>(new VisibleControlWithName("PropertyButton").Matches);

                property.Command.Execute(null);
                window.Pump();
                Assert.True(where[0].PropertyPicker.IsOpen);
                window.Press(PhysicalKey.Escape);
                Assert.False(where[0].PropertyPicker.IsOpen);
                Assert.True(property.IsFocused);
            }
        }
    }

    /// <summary>
    /// Tab and Shift+Tab visit the controls of a clause row by row in the order they are seen, with the add button, which stands in
    /// the keyword's column, before the controls of the row it is level with.
    /// </summary>
    [AvaloniaFact]
    public async Task TabAndShiftTabVisitTheClauseInTheOrderItIsSeenWithTheAddButtonInTheKeywordColumn()
    {
        var rule = /*lang=json,strict*/ """{"rules":[{"id":"TEAM005","language":"csharp","for":"method","severity":"block","title":"Short methods","paths":["src/Billing/**"],"where":{"declaredAccess":"public"},"require":{"documentationPresent":true,"lines":{"atMost":40}}}]}""";

        using(var shell = new ShellHost(new ShellHostParts { Settings = rule }))
        {
            await Signals.FileRulesArrived(shell.Model.Rules);

            using(var window = new ViewHost(new MainWindow { DataContext = shell.Model, Width = 1440, Height = 900 }))
            {
                shell.Model.ShowRules();
                window.Pump();
                shell.Model.Rules.SelectedItem = OnlyTeamRow(shell.Model.Rules);
                window.Pump();
                var page = shell.Model.Rules.CurrentPage;

                page.RequireFlow[1].MakeRange();
                page.RequireFlow[1].SetValues(_fiftyAndForty);
                window.Pump();

                // the add button stands in the keyword's column, left of the flow
                var flow = window.Find<TokenFlow>(IsShownFlowWithAddRequirement);
                var add = window.Find<Button>(new VisibleControlWithClass("addrequirement").Matches);

                Assert.True(add.TranslatePoint(new Point(0, 0), flow).Value.X < 0);

                // Tab and Shift+Tab visit the controls row by row, and the button that stands level with the last row comes before that row's controls
                var controls = FocusableShownButtonsIn(flow);
                var addTop = add.TranslatePoint(new Point(0, 0), flow).Value.Y;
                var seen = ButtonsOtherThan(controls, add);
                var level = FirstIndexAtOrBelow(seen, flow, addTop);

                Assert.True(level > 0);
                seen.Insert(level, add);

                var forward = new List<Control>();

                controls[0].Focus(NavigationMethod.Tab);

                for(var i = 0; i < controls.Count; i++)
                {
                    forward.Add((Control)window.Window.FocusManager.GetFocusedElement());
                    window.Press(PhysicalKey.Tab);
                }

                Assert.Equal(Descriptions(seen), Descriptions(forward));

                // within a condition the keys visit what is drawn first: the comparison, then the remove button to its right
                var removes = IndexesOfRemoveButtons(forward);

                Assert.NotEmpty(removes);

                foreach(var index in removes)
                {
                    Assert.Equal("ComparisonButton", forward[index - 1].Name);
                }

                var backward = new List<Control>();

                seen[seen.Count - 1].Focus(NavigationMethod.Tab);

                for(var i = 0; i < controls.Count; i++)
                {
                    backward.Add((Control)window.Window.FocusManager.GetFocusedElement());
                    window.Press(PhysicalKey.Tab, RawInputModifiers.Shift);
                }

                backward.Reverse();
                Assert.Equal(Descriptions(seen), Descriptions(backward));
            }
        }
    }

    private static double Middle(Control control, Visual flow)
    {
        return control.TranslatePoint(new Point(0, 0), flow).Value.Y + (control.Bounds.Height / 2);
    }

    private static string Describe(Control control)
    {
        return $"{control.Name}:{AutomationProperties.GetName(control)}";
    }

    private static List<string> Descriptions(IEnumerable<Control> controls)
    {
        var descriptions = new List<string>();

        foreach(var control in controls)
        {
            descriptions.Add(Describe(control));
        }

        return descriptions;
    }

    private static string NameOfRow(ViewHost window, TeamRuleRowViewModel row)
    {
        var root = window.Find<Grid>(new ControlWithNameShowingData("RowRoot", row).Matches);

        if(root == null)
            return null;

        return AutomationProperties.GetName(root);
    }

    private static TeamRuleRowViewModel FirstTeamRow(RulesViewModel rules, string id)
    {
        foreach(var item in rules.Items)
        {
            if(item is TeamRuleRowViewModel row && string.CompareOrdinal(row.Id, id) == 0)
                return row;
        }

        throw new InvalidOperationException("The list has no row for " + id + ".");
    }

    private static TeamRuleRowViewModel OnlyTeamRow(RulesViewModel rules)
    {
        var rows = new List<TeamRuleRowViewModel>();

        foreach(var item in rules.Items)
        {
            if(item is TeamRuleRowViewModel row)
                rows.Add(row);
        }

        return Assert.Single(rows);
    }

    private static bool IsShownFlowWithAddRequirement(TokenFlow flow)
    {
        if(!flow.IsEffectivelyVisible)
            return false;

        foreach(var child in flow.Children)
        {
            if(child is ContentPresenter presenter && presenter.Content is AddRequirementItem)
                return true;
        }

        return false;
    }

    private static List<Button> FocusableShownButtonsIn(Visual flow)
    {
        var buttons = new List<Button>();

        foreach(var visual in flow.GetVisualDescendants())
        {
            if(visual is Button button && button.Focusable && button.IsEffectivelyVisible)
                buttons.Add(button);
        }

        return buttons;
    }

    private static List<Button> ButtonsOtherThan(List<Button> buttons, Button excluded)
    {
        var others = new List<Button>();

        foreach(var button in buttons)
        {
            if(!ReferenceEquals(button, excluded))
                others.Add(button);
        }

        return others;
    }

    private static int FirstIndexAtOrBelow(List<Button> buttons, Visual flow, double top)
    {
        for(var i = 0; i < buttons.Count; i++)
        {
            if(Middle(buttons[i], flow) >= top)
                return i;
        }

        return -1;
    }

    private static List<int> IndexesOfRemoveButtons(List<Control> controls)
    {
        var indexes = new List<int>();

        for(var i = 0; i < controls.Count; i++)
        {
            if(controls[i].Classes.Contains("remove"))
                indexes.Add(i);
        }

        return indexes;
    }
}