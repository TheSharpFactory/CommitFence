using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// The page of a rule that .editorconfig sets. It is one view, bound to whichever file rule is chosen. It has no control
/// that changes the rule; its one button opens the file.
/// </summary>
internal sealed partial class FileRulePageView : UserControl
{
    private static double ContentMost { get; } = 900;

    public FileRulePageView()
    {
        InitializeComponent();
        Sheet.SizeChanged += OnSheetSizeChanged;
    }

    /// <summary>
    /// Tells the page whether the window shows one pane: the page then has a back button and its sides are 24.
    /// </summary>
    public void SetOnePane(bool onePane)
    {
        Classes.Set("onepane", onePane);
        Grid.SetRow(StatePanel, onePane ? 1 : 0);
        Grid.SetColumn(StatePanel, onePane ? 0 : 1);
        Grid.SetColumnSpan(StatePanel, onePane ? 2 : 1);
    }

    private void OnSheetSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Fit();
    }

    private void Fit()
    {
        // as wide as the page of a team rule: the whole room up to 900
        var room = Sheet.Bounds.Width - Sheet.Padding.Left - Sheet.Padding.Right;

        if(room > 0)
            SheetContent.Width = Math.Min(ContentMost, room);
    }

    /// <summary>
    /// Puts the keyboard on the first stop of the page: the back button in one pane, "Open at line N" otherwise.
    /// </summary>
    public void FocusEntry()
    {
        var back = this.FindControl<Button>("BackButton");

        if(back != null && back.IsEffectivelyVisible)
        {
            back.Focus(NavigationMethod.Tab);
            return;
        }

        foreach(var button in this.GetVisualDescendants().OfType<Button>())
        {
            if(button.IsEffectivelyVisible)
            {
                button.Focus(NavigationMethod.Tab);
                return;
            }
        }
    }
}