using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;

namespace CF.App.Exemptions;

/// <summary>
/// The Exemptions screen. It lays the sheet out for the width it has (two columns from 1304 wide of window, one under), keeps the panel
/// "By rule" in view while the page scrolls, and carries the keys: Right and Left on a file or an exemption, Esc to end the search, a
/// chosen rule or the view of those with no reason. The window's launcher opens the files.
/// </summary>
internal sealed partial class ExemptionsView : UserControl
{
    private ExemptionsViewModel _model;

    public ExemptionsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        SizeChanged += OnViewSizeChanged;
        Rows.AddHandler(ScrollViewer.ScrollChangedEvent, OnRowsScrolled);
        Rows.AddHandler(KeyDownEvent, OnRowKeyDown, RoutingStrategies.Bubble);
        SidePanel.SizeChanged += OnSidePanelSizeChanged;
        SidePanel.PointerWheelChanged += OnPanelWheel;
        AddHandler(KeyDownEvent, OnEscape, RoutingStrategies.Bubble);
    }

    /// <summary>
    /// The scroll viewer of the list of rows: the first one under it (the ones in its rows come after).
    /// </summary>
    private ScrollViewer Scroller
    {
        get
        {
            if(field == null)
                field = FindFirstScrollViewer(Rows);

            return field;
        }
    }

    /// <summary>
    /// Ctrl+F: the keyboard goes to the search, with its text selected. The search stands in the head of the list, which may have
    /// scrolled away: the list goes back to its top first.
    /// </summary>
    public void FocusSearch()
    {
        if(Scroller != null)
            Scroller.Offset = new Vector(0, 0);

        Rows.UpdateLayout();
        var search = FindSearchBox(Rows);

        if(search != null)
        {
            search.Focus();
            search.SelectAll();
        }
    }

    private void OnViewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyLayout(PageLayout.WindowWidthOf(e.NewSize.Width));
    }

    private void OnSidePanelSizeChanged(object sender, SizeChangedEventArgs e)
    {
        KeepPanelInView();
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_model != null)
            _model.OpenLineRequested -= OnOpenLineRequested;

        _model = DataContext as ExemptionsViewModel;
        if(_model != null)
            _model.OpenLineRequested += OnOpenLineRequested;

        ApplyLayout(PageLayout.WindowWidthOf(Bounds.Width));
    }

    private void ApplyLayout(double windowWidth)
    {
        var twoPanes = PageLayout.IsTwoPanes(windowWidth);

        Classes.Set("onepane", !twoPanes);
        Head.IsOnePane = !twoPanes;
        if(_model != null)
            _model.IsOnePane = !twoPanes;
    }

    private void OnRowsScrolled(object sender, ScrollChangedEventArgs e)
    {
        if(ReferenceEquals(e.Source, Scroller))
            KeepPanelInView();
    }

    /// <summary>
    /// The panel stands over the page, not in it: it keeps its place until the page's end comes up under it, and then it goes up with
    /// the page.
    /// </summary>
    private void KeepPanelInView()
    {
        if(Scroller == null || !SidePanel.IsEffectivelyVisible)
            return;

        var shift = PageLayout.PanelShift(Scroller.Offset.Y, Scroller.Extent.Height, SidePanel.Bounds.Height);

        SidePanel.RenderTransform = new TranslateTransform(0, shift);
    }

    /// <summary>
    /// The wheel over the panel scrolls the page, as it would if the panel were a part of it.
    /// </summary>
    private void OnPanelWheel(object sender, PointerWheelEventArgs e)
    {
        if(Scroller == null)
            return;

        var furthest = Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height);

        Scroller.Offset = new Vector(Scroller.Offset.X, Math.Clamp(Scroller.Offset.Y - (e.Delta.Y * PageLayout.WheelStep), 0, furthest));
        e.Handled = true;
    }

    /// <summary>
    /// A file's line or an exemption: Right opens it and Left folds it (Enter and Space press the button).
    /// </summary>
    private void OnRowKeyDown(object sender, KeyEventArgs e)
    {
        var button = e.Source as Button;

        if(button == null || (e.Key != Key.Right && e.Key != Key.Left))
            return;

        var open = e.Key == Key.Right;

        if(button.DataContext is ExemptionFileViewModel file && button.Classes.Contains("exfile"))
        {
            file.IsOpen = open;
        }
        else if(button.DataContext is ExemptionRowViewModel row && button.Classes.Contains("exrow"))
        {
            row.IsOpen = open;
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void OnRowActionClicked(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;

        if(button == null || !button.IsFocused)
            return;

        var action = button.DataContext as ExemptionRowAction;

        if(action == null || !action.IsQuiet)
            return;

        var actions = button.FindAncestorOfType<ItemsControl>();

        if(actions == null)
            return;

        // Show all is replaced by the first newly revealed line at the same index.
        var index = actions.Items.IndexOf(action);
        var focus = new ExemptionActionFocusWork(actions, index);

        Dispatcher.UIThread.Post(focus.Run, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Esc ends a text in the search first; then a chosen rule or the view of those with no reason.
    /// </summary>
    private void OnEscape(object sender, KeyEventArgs e)
    {
        if(e.Key != Key.Escape || _model == null)
            return;

        if(e.Source is TextBox box && string.CompareOrdinal(box.Name, "Search") == 0 && _model.HasSearch)
        {
            _model.SearchText = string.Empty;
        }
        else if(!_model.EscapePressed())
        {
            return;
        }

        e.Handled = true;
    }

    private async void OnOpenLineRequested(string path, int line)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        var launcher = topLevel != null ? topLevel.Launcher : null;

        if(launcher != null)
            await SourceFileLauncher.OpenAsync(launcher, path, line);
    }

    /// <summary>
    /// The files and exemptions that are drawn: the visual descendants that are buttons of a file's line or an exemption's header.
    /// </summary>
    public IReadOnlyList<Button> RowButtons()
    {
        var buttons = new List<Button>();

        foreach(var visual in Rows.GetVisualDescendants())
        {
            if(visual is Button button && (button.Classes.Contains("exfile") || button.Classes.Contains("exrow")))
                buttons.Add(button);
        }

        return buttons;
    }

    private static ScrollViewer FindFirstScrollViewer(Visual root)
    {
        foreach(var visual in root.GetVisualDescendants())
        {
            if(visual is ScrollViewer viewer)
                return viewer;
        }

        return null;
    }

    private static TextBox FindSearchBox(Visual root)
    {
        foreach(var visual in root.GetVisualDescendants())
        {
            if(visual is TextBox box && string.CompareOrdinal(box.Name, "Search") == 0)
                return box;
        }

        return null;
    }
}