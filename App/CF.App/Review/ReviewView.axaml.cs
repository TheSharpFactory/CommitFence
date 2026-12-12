using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Parts;

namespace CF.App.Review;

/// <summary>
/// The Review screen for the changes a push would send. It lays the sheet out for the width it has (two columns from 1304
/// wide of window, one under), keeps the panel in view while the sheet scrolls, and brings a file to the top when the panel asks.
/// </summary>
internal sealed partial class ReviewView : UserControl
{
    private static double FolderButtonLeast { get; } = 180;
    private static double FolderButtonMost { get; } = 320;
    private static double StagedTile { get; } = 58;

    private ReviewViewModel _model;

    public ReviewView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        SizeChanged += OnViewSizeChanged;
        Rows.AddHandler(ScrollViewer.ScrollChangedEvent, OnRowsScrolled);
        SidePanel.SizeChanged += OnPanelSizeChanged;
        SidePanel.PointerWheelChanged += OnPanelWheel;
        EmptyBlock.SizeChanged += OnEmptyBlockSizeChanged;
        EmptyBlockBody.SizeChanged += OnEmptyBlockSizeChanged;
        StagedHead.SizeChanged += OnStagedSizeChanged;
        StagedActions.SizeChanged += OnStagedSizeChanged;
        Rows.AddHandler(KeyDownEvent, OnFileKeyDown, RoutingStrategies.Bubble);
        AddHandler(KeyDownEvent, OnEscape, RoutingStrategies.Bubble);
    }

    private void OnViewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyLayout(PageLayout.WindowWidthOf(e.NewSize.Width));
    }

    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e)
    {
        KeepPanelInView();
    }

    private void OnEmptyBlockSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceEmptyBlock();
    }

    private void OnStagedSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceStatusSlot();
    }

    /// <summary>
    /// A file's line: Right opens it and Left folds it (Enter and Space press the button).
    /// </summary>
    private void OnFileKeyDown(object sender, KeyEventArgs e)
    {
        var button = e.Source as Button;
        var group = button == null ? null : button.DataContext as FileGroupViewModel;

        if(group == null || !button.Classes.Contains("fileline"))
            return;

        if(e.Key == Key.Right)
        {
            group.IsOpen = true;
        }
        else if(e.Key == Key.Left)
        {
            group.IsOpen = false;
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    /// <summary>
    /// The finding whose header or body holds the keyboard.
    /// </summary>
    private static FindingViewModel FindingOf(object source)
    {
        for(var visual = source as Visual; visual != null; visual = visual.GetVisualParent())
        {
            if(visual is StyledElement element && element.DataContext is FindingViewModel finding)
                return finding;
        }

        return null;
    }

    /// <summary>
    /// Escape ends a rule chosen (and closes the picker first, when it is open).
    /// </summary>
    private void OnEscape(object sender, KeyEventArgs e)
    {
        if(e.Key == Key.O && e.KeyModifiers == KeyModifiers.Control)
        {
            var finding = FindingOf(e.Source);

            if(finding != null && finding.Source.OpenSourceCommand.CanExecute(null))
            {
                finding.Source.OpenSourceCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        if(e.Key == Key.Escape && _model != null && _model.EscapePressed())
            e.Handled = true;
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_model != null)
        {
            _model.FileRevealRequested -= OnFileRevealRequested;
            _model.FindingFocusRequested -= OnFindingFocusRequested;
            _model.OpenFileRequested -= OnOpenFileRequested;
            _model.OpenLineRequested -= OnOpenLineRequested;
            _model.Picker.ChooseRequested -= OnChooseRequested;
            _model.Check.CheckedAgain -= OnCheckedAgain;
        }

        _model = DataContext as ReviewViewModel;
        if(_model != null)
        {
            _model.Clipboard = new TopLevelClipboard(this);
            if(_model.EditorName == null)
                _model.EditorName = SourceFileLauncher.FindEditorName();
        }

        if(_model != null)
        {
            _model.FileRevealRequested += OnFileRevealRequested;
            _model.FindingFocusRequested += OnFindingFocusRequested;
            _model.OpenFileRequested += OnOpenFileRequested;
            _model.OpenLineRequested += OnOpenLineRequested;
            _model.Picker.ChooseRequested += OnChooseRequested;
            _model.Check.CheckedAgain += OnCheckedAgain;
            _ = _model.RefreshAsync();
        }

        ApplyLayout(PageLayout.WindowWidthOf(Bounds.Width));
    }

    private void ApplyLayout(double windowWidth)
    {
        var twoPanes = PageLayout.IsTwoPanes(windowWidth);

        Classes.Set("onepane", !twoPanes);
        if(_model != null)
            _model.Pane.IsOnePane = !twoPanes;

        var side = PageLayout.Side(twoPanes);

        ((Border)Bar.Parent).Padding = new Thickness(side, 4, side, 12);
        Bar.MaxWidth = PageLayout.FrameMost(twoPanes);
        PlaceBarParts(twoPanes);
    }

    /// <summary>
    /// From 1304 wide the bar is one line: the word, the choice (four segments of 180), the folder button taking the room left (at
    /// least 180, at most 320) and the run button. In one pane the four segments do not fit beside the word: the first line holds the
    /// word, the folder button and the run button, and the choice takes the second line, as wide as the bar.
    /// </summary>
    private void PlaceBarParts(bool twoPanes)
    {
        var choiceColumn = BarGrid.ColumnDefinitions[2];
        var folderColumn = BarGrid.ColumnDefinitions[4];
        var folderAt = twoPanes ? 4 : 2;

        choiceColumn.Width = twoPanes ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        choiceColumn.MinWidth = twoPanes ? 0 : FolderButtonLeast;
        choiceColumn.MaxWidth = twoPanes ? double.PositiveInfinity : FolderButtonMost;
        folderColumn.MinWidth = twoPanes ? FolderButtonLeast : 0;
        folderColumn.MaxWidth = twoPanes ? FolderButtonMost : 0;
        folderColumn.Width = twoPanes ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(Choice, twoPanes ? 0 : 1);
        Grid.SetColumn(Choice, twoPanes ? 2 : 0);
        Grid.SetColumnSpan(Choice, twoPanes ? 1 : 7);
        Choice.HorizontalAlignment = twoPanes ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Stretch;
        Choice.Margin = twoPanes ? new Thickness(0) : new Thickness(0, 8, 0, 0);
        FolderButton.MinWidth = FolderButtonLeast;
        FolderButton.MaxWidth = FolderButtonMost;
        Grid.SetRow(FolderButton, 0);
        Grid.SetColumn(FolderButton, folderAt);
        Grid.SetColumnSpan(FolderButton, 1);
        FolderButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        FolderButton.Margin = new Thickness(0);
    }

    /// <summary>
    /// The scroll viewer of the list of rows: the first one under it (the ones in its rows come after).
    /// </summary>
    private ScrollViewer Scroller
    {
        get
        {
            if(field != null)
                return field;

            foreach(var descendant in Rows.GetVisualDescendants())
            {
                if(descendant is ScrollViewer viewer)
                {
                    field = viewer;
                    break;
                }
            }

            return field;
        }
    }

    private void OnRowsScrolled(object sender, ScrollChangedEventArgs e)
    {
        if(ReferenceEquals(e.Source, Scroller))
            KeepPanelInView();
    }

    /// <summary>
    /// The panel stands over the page, not in it: it keeps its place until the page's end comes up under it, and then it goes up with
    /// the page (and so a panel higher than the room it has is seen to its end).
    /// </summary>
    private void KeepPanelInView()
    {
        if(Scroller == null || !SidePanel.IsEffectivelyVisible)
            return;

        var shift = PageLayout.PanelShift(Scroller.Offset.Y, Scroller.Extent.Height, SidePanel.Bounds.Height);

        SidePanel.RenderTransform = new TranslateTransform(0, shift);
    }

    /// <summary>
    /// The wheel over the panel scrolls the page, as it did when the panel was a part of it.
    /// </summary>
    private void OnPanelWheel(object sender, PointerWheelEventArgs e)
    {
        if(Scroller == null)
            return;

        var furthest = Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height);

        Scroller.Offset = new Vector(Scroller.Offset.X, Math.Clamp(Scroller.Offset.Y - (e.Delta.Y * PageLayout.WheelStep), 0, furthest));
        e.Handled = true;
    }

    private void OnFileRevealRequested(FileGroupViewModel group)
    {
        var reveal = new ReviewFileReveal(this, group);

        Dispatcher.UIThread.Post(reveal.Run, DispatcherPriority.Loaded);
    }

    public void BringToTop(FileGroupViewModel group)
    {
        if(_model == null || Scroller == null)
            return;

        var index = _model.Items.IndexOf(group);

        if(index < 0)
            return;

        Rows.ScrollIntoView(index);
        Rows.UpdateLayout();

        var container = Rows.ContainerFromIndex(index) as Control;

        if(container == null)
            return;

        var top = container.TranslatePoint(new Point(0, 0), Scroller);

        if(top.HasValue)
            Scroller.Offset = new Vector(0, Math.Max(0, Scroller.Offset.Y + top.Value.Y));
    }

    private void OnFindingFocusRequested(FindingViewModel finding)
    {
        var focus = new ReviewFindingFocus(this, finding);

        Dispatcher.UIThread.Post(focus.Run, DispatcherPriority.Loaded);
    }

    public void FocusFinding(FindingViewModel finding)
    {
        var index = _model == null ? -1 : _model.Items.IndexOf(finding);

        if(index < 0 || !IsEffectivelyVisible)
            return;

        Rows.ScrollIntoView(index);
        Rows.UpdateLayout();

        if(Rows.ContainerFromIndex(index) is Control container)
        {
            foreach(var descendant in container.GetVisualDescendants())
            {
                if(descendant is Button button && button.Classes.Contains("findinghead"))
                {
                    button.Focus(NavigationMethod.Tab);
                    return;
                }
            }
        }
    }

    private async void OnOpenLineRequested(string path, int line)
    {
        var top = TopLevel.GetTopLevel(this);
        var launcher = top == null ? null : top.Launcher;

        if(launcher != null)
            await SourceFileLauncher.OpenAsync(launcher, path, line);
    }

    private async void OnOpenFileRequested(string path)
    {
        var top = TopLevel.GetTopLevel(this);
        var launcher = top == null ? null : top.Launcher;

        if(launcher != null)
            await launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    /// <summary>
    /// The system's own dialog at the repository's root, for a folder or for a project file; what it answers is the folder
    /// button's new value (nothing is started).
    /// </summary>
    private async void OnChooseRequested(bool folder)
    {
        var top = TopLevel.GetTopLevel(this);

        if(top == null || _model == null)
            return;

        var start = await top.StorageProvider.TryGetFolderFromPathAsync(_model.FolderRoot);
        var path = (string)null;

        if(folder)
        {
            var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose a folder", AllowMultiple = false, SuggestedStartLocation = start });

            path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        }
        else
        {
            var projects = new FilePickerFileType("Project files") { Patterns = new string[] { "*.csproj" } };
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose a project file", AllowMultiple = false, SuggestedStartLocation = start, FileTypeFilter = new FilePickerFileType[] { projects } });

            path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }

        if(path != null)
            _model.UseTarget(path);
    }

    /// <summary>
    /// "Check again" read the index again: the button that was pressed may be gone, so the keyboard goes to the action that leads now.
    /// </summary>
    private void OnCheckedAgain(VerdictKind kind)
    {
        var target = StagedCheckAgainButton;

        if(kind == VerdictKind.StagedReady)
        {
            target = StagedRunButton;
        }
        else if(kind == VerdictKind.StagedUnreadable)
        {
            target = TryAgainButton;
        }

        var focus = new ReviewVerdictFocus(this, kind, target);

        Dispatcher.UIThread.Post(focus.Run, DispatcherPriority.Loaded);
    }

    public void FocusCheckedAgain(VerdictKind kind, Button target)
    {
        // by the time the focus runs another lookup may have replaced the answer: the target is only taken while that answer still stands
        if(_model != null && _model.Verdict.Kind == kind)
            target.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// Puts the keyboard on the run button, the first stop that is the screen's own.
    /// </summary>
    public void FocusRunButton()
    {
        var button = VisibleRunButton();

        button.Focus(NavigationMethod.Tab);
    }

    private BusyButton VisibleRunButton()
    {
        if(RunButton.IsEffectivelyVisible)
            return RunButton;

        if(BlockRunButton.IsEffectivelyVisible)
            return BlockRunButton;

        return StagedRunButton.IsEffectivelyVisible ? StagedRunButton : BlockRunButton;
    }

    /// <summary>
    /// The slot that answers Check again stands in the title row, 200 wide, left of the buttons. When the title, the buttons and the slot
    /// do not fit the row together, the slot takes its own row under the title, so that nothing is cut and nothing moves.
    /// </summary>
    private void PlaceStatusSlot()
    {
        if(!IsLoaded || StagedHead.Bounds.Width <= 0)
            return;

        StagedActions.Measure(Size.Infinity);
        StagedTitle.Measure(Size.Infinity);
        var slot = StatusSlot.IsVisible ? StatusSlot.Width + 8 : 0;
        var buttons = StagedActions.DesiredSize.Width - (StatusSlot.Parent == StagedActions ? slot : 0);
        var need = StagedTile + StagedTitle.DesiredSize.Width + buttons + slot;
        var inline = need <= StagedHead.Bounds.Width;

        if(inline && StatusSlot.Parent != StagedActions)
        {
            StatusRow.Child = null;
            StatusRow.IsVisible = false;
            StagedActions.Children.Insert(0, StatusSlot);
        }
        else if(!inline && StatusSlot.Parent == StagedActions)
        {
            StagedActions.Children.Remove(StatusSlot);
            StatusRow.Child = StatusSlot;
            StatusSlot.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            StatusRow.IsVisible = true;
        }
    }

    /// <summary>
    /// Puts the block before a review across its pane, its middle at 40 percent of the pane's height and its top at least 32 below the pane's top.
    /// </summary>
    private void PlaceEmptyBlock()
    {
        if(EmptyBlock.Bounds.Height <= 0 || EmptyBlockBody.Bounds.Height <= 0)
            return;

        var top = PageLayout.EmptyBlockTop(EmptyBlock.Bounds.Height, EmptyBlockBody.Bounds.Height);

        if(Math.Abs(EmptyBlockBody.Margin.Top - top) > 0.5)
            EmptyBlockBody.Margin = new Thickness(32, top, 32, 0);
    }

    /// <summary>
    /// The files and findings that are drawn: the visual descendants that are buttons of a file's line or a finding's header.
    /// </summary>
    public IReadOnlyList<Button> FileLineButtons()
    {
        var buttons = new List<Button>();

        foreach(var descendant in Rows.GetVisualDescendants())
        {
            if(descendant is Button button && button.Classes.Contains("fileline"))
                buttons.Add(button);
        }

        return buttons;
    }
}