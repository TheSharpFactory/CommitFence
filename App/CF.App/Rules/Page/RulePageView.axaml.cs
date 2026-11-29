using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.Core.Code;
using CF.Core.Collections;

namespace CF.App.Rules.Page;

/// <summary>
/// The page of a rule. Its code does what only a view can: the keys for the tokens (open a
/// picker with F4 or Alt+Down, Delete removes a condition, Space flips a true or false value, F2 renames), the width of the
/// title (as wide as its text), and which line the right end of the first row stands on.
/// </summary>
internal sealed partial class RulePageView : UserControl
{
    private static double TitleFontSize { get; } = 28;

    private static double TitleRoom { get; } = 10;

    private static double TitleLetterSpacing { get; } = -0.7;

    private static double ContentMost { get; } = 900;

    private static double TitleLeast { get; } = 160;

    private static double RenameRoom { get; } = 110;

    private static double HeadGap { get; } = 8;

    private static double IdLeast { get; } = 48;

    private RulePageViewModel _page;
    private ControlRole _afterRemoval;

    public RulePageView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Sheet.SizeChanged += OnSheetSizeChanged;
        Scroller.SizeChanged += OnHeadPartSizeChanged;
        HeadRow.SizeChanged += OnHeadPartSizeChanged;
        RightGroup.SizeChanged += OnHeadPartSizeChanged;
        LeftGroup.SizeChanged += OnHeadPartSizeChanged;
        Loaded += OnLoaded;
        Scroller.ScrollChanged += OnScrollerScrolled;
        TitleBox.TextChanged += OnTitleTextChanged;
        LayoutUpdated += OnLayoutUpdated;
        IdBox.GotFocus += OnIdFocusChanged;
        IdBox.LostFocus += OnIdFocusChanged;
        DraftIdLine.PropertyChanged += OnDraftIdLinePropertyChanged;
        AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnKeyUpTunnel, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTextInputTunnel, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Whether the window shows one pane: the page then has a back button and its sides are 24.
    /// </summary>
    public void SetOnePane(bool onePane)
    {
        Classes.Set("onepane", onePane);
        HeadRow.HorizontalAlignment = onePane ? Avalonia.Layout.HorizontalAlignment.Center : Avalonia.Layout.HorizontalAlignment.Left;
    }

    /// <summary>
    /// Puts the keyboard on the first stop of the page: the back button in one pane, the title otherwise. In one pane the list
    /// is gone when the page comes over it, and the keyboard goes with the person.
    /// </summary>
    public void FocusEntry()
    {
        if(_page != null && _page.IsDraft)
        {
            FocusId();
            return;
        }

        var back = FindBackButton();

        if(back != null)
        {
            back.Focus(NavigationMethod.Tab);
        }
        else
        {
            FocusTitle();
        }
    }

    /// <summary>
    /// Puts the keyboard in the title with the caret at its end (F2, Rename, Enter on a row).
    /// </summary>
    public void FocusId()
    {
        if(IdBox.Focus(NavigationMethod.Tab))
            IdBox.SelectAll();
    }

    public void FocusTitle()
    {
        TitleBox.Focus();

        if(TitleBox.Text == null)
        {
            TitleBox.CaretIndex = 0;
        }
        else
        {
            TitleBox.CaretIndex = TitleBox.Text.Length;
        }
    }

    /// <summary>
    /// The keyboard stops of the page in this order: the back button in one pane, the title,
    /// Rename, the parts of the sentence in reading order, the choice of effect, Paste, Clear, the code box, and then the
    /// switch, Discard, Save rule and the More button. The back button and draft ID stay first; the other controls in the head
    /// are moved to the end.
    /// </summary>
    public IReadOnlyList<InputElement> TabStops()
    {
        var all = new List<InputElement>();

        foreach(var visual in InTabOrder(this))
        {
            if(visual is InputElement stop && IsKeyboardStop(stop))
                all.Add(stop);
        }

        var inHead = new List<InputElement>();
        var elsewhere = new List<InputElement>();

        foreach(var stop in all)
        {
            if(Head.IsVisualAncestorOf(stop))
            {
                inHead.Add(stop);
            }
            else
            {
                elsewhere.Add(stop);
            }
        }

        var stops = new List<InputElement>();

        foreach(var stop in inHead)
        {
            if(IsFirstInHead(stop))
                stops.Add(stop);
        }

        stops.AddRange(elsewhere);

        foreach(var stop in inHead)
        {
            if(!IsFirstInHead(stop))
                stops.Add(stop);
        }

        return stops;
    }

    /// <summary>
    /// Puts the keyboard on the control a role names, when the page has it. False when it has not.
    /// </summary>
    public bool TryFocusRole(ControlRole wanted)
    {
        var own = new List<InputElement>();

        foreach(var stop in TabStops())
        {
            if(ReferenceEquals(stop.DataContext, wanted.Item))
                own.Add(stop);
        }

        if(wanted.Role >= own.Count)
            return false;

        own[wanted.Role].Focus(NavigationMethod.Tab);

        return true;
    }

    /// <summary>
    /// The descendants of the visual in tree order, except that the items of a token flow come in the order the flow set for them:
    /// the order they are seen.
    /// </summary>
    private static IEnumerable<Visual> InTabOrder(Visual parent)
    {
        var children = new List<Visual>(parent.GetVisualChildren());

        if(parent is TokenFlow)
            StableSort.Sort(children, CompareByTabIndex);

        foreach(var child in children)
        {
            yield return child;

            foreach(var inside in InTabOrder(child))
            {
                yield return inside;
            }
        }
    }

    private static int CompareByTabIndex(Visual left, Visual right)
    {
        return TabIndexOf(left).CompareTo(TabIndexOf(right));
    }

    private static int TabIndexOf(Visual visual)
    {
        if(visual is InputElement item)
            return KeyboardNavigation.GetTabIndex(item);

        return int.MaxValue;
    }

    /// <summary>
    /// A control named by what it belongs to and which of that thing's controls it is.
    /// </summary>
    private static ControlRole RoleOf(IReadOnlyList<InputElement> stops, int index)
    {
        var item = stops[index].DataContext;
        var before = 0;

        for(var i = 0; i < index; i++)
        {
            if(ReferenceEquals(stops[i].DataContext, item))
                before++;
        }

        return new ControlRole(item, before);
    }

    /// <summary>
    /// Typing on a path token opens its picker with the character in the field; typing a number or a text on a comparison token
    /// does the same for the value.
    /// </summary>
    private static void OnTextInputTunnel(object sender, TextInputEventArgs e)
    {
        if(!(e.Source is Button button) || string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]))
            return;

        if(button.DataContext is PathPieceViewModel path)
        {
            path.Open(e.Text);
            e.Handled = true;
            return;
        }

        if(button.DataContext is ConditionViewModel condition && button.Classes.Contains("comparison") && condition.OpenComparisonPicker(true, e.Text))
            e.Handled = true;
    }

    /// <summary>
    /// Opens the picker of the token that has the keyboard, with the highlight on the entry in force.
    /// </summary>
    private static bool OpenPickerOf(Button button)
    {
        if(button.DataContext is PathPieceViewModel path)
        {
            path.Open();
            return true;
        }

        if(button.DataContext is ConditionViewModel condition)
        {
            if(button.Classes.Contains("comparison"))
            {
                condition.OpenComparisonPicker(true);
            }
            else
            {
                condition.OpenPropertyPicker(true);
            }

            return true;
        }

        if(!(button.DataContext is RulePageViewModel page))
            return false;

        if(button.Name == "ArtifactButton")
        {
            page.OpenArtifactPicker(true);
            return true;
        }

        if(button.Name == "LanguageButton")
        {
            page.OpenLanguagePicker(true);
            return true;
        }

        if(button.Name == "KindButton")
        {
            page.OpenKindPicker(true);
            return true;
        }

        return false;
    }

    private static bool Handle(Button button, KeyEventArgs e)
    {
        var isToken = button.Classes.Contains("token") || button.Classes.Contains("kw");

        if(isToken && (e.Key == Key.F4 || (e.Key == Key.Down && e.KeyModifiers.HasFlag(KeyModifiers.Alt))))
            return OpenPickerOf(button);

        if(e.Key == Key.Delete && button.DataContext is PathPieceViewModel path)
        {
            path.RemoveCommand.Execute(null);
            return true;
        }

        if(!(button.DataContext is ConditionViewModel condition))
            return false;

        if(e.Key == Key.Delete && condition.CanRemove)
        {
            condition.RemoveCommand.Execute(null);
            return true;
        }

        return e.Key == Key.Space && button.Classes.Contains("comparison") && condition.FlipBoolean();
    }

    private static int IndexOfStopHolding(IReadOnlyList<InputElement> stops, Visual focused)
    {
        for(var i = 0; i < stops.Count; i++)
        {
            if(ReferenceEquals(stops[i], focused) || stops[i].IsVisualAncestorOf(focused))
                return i;
        }

        return -1;
    }

    private Button FindBackButton()
    {
        foreach(var descendant in this.GetVisualDescendants())
        {
            if(descendant is Button button && button.Classes.Contains("back") && button.IsEffectivelyVisible)
                return button;
        }

        return null;
    }

    private Button FindAddRequirementButton()
    {
        foreach(var descendant in this.GetVisualDescendants())
        {
            if(descendant is Button button && button.Classes.Contains("addrequirement"))
                return button;
        }

        return null;
    }

    /// <summary>
    /// Whether a control of the page is one the keyboard stops on: it takes the keyboard, is seen and enabled, is not a choice that
    /// is not selected, and is not part of the code box but its text area.
    /// </summary>
    private bool IsKeyboardStop(InputElement stop)
    {
        if(!stop.Focusable || !stop.IsTabStop || !stop.IsEffectivelyVisible || !stop.IsEffectivelyEnabled)
            return false;

        if(stop is ListBoxItem item && !item.IsSelected)
            return false;

        var editor = TryIt.Editor;

        return ReferenceEquals(stop, editor.TextArea) || (!ReferenceEquals(stop, editor) && !editor.IsVisualAncestorOf(stop));
    }

    private bool IsFirstInHead(InputElement stop)
    {
        if(ReferenceEquals(stop, IdBox) || ReferenceEquals(stop, IdFix))
            return true;

        return stop is Button button && button.Classes.Contains("back");
    }

    /// <summary>
    /// The keyboard moves to the add button of the require clause: the remove button it was on went with the requirement.
    /// </summary>
    private void FocusRequireAdd()
    {
        _afterRemoval = null;
        Dispatcher.UIThread.Post(FocusAddRequirementButton, DispatcherPriority.Loaded);
    }

    private void FocusAddRequirementButton()
    {
        var button = FindAddRequirementButton();

        if(button != null)
            button.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// The reason the rule cannot be saved was followed: the keyboard goes to the token it is about, or to the title.
    /// </summary>
    private void FocusBlocker(object target)
    {
        if(target is RulePageViewModel)
        {
            FocusRefusedId();
            return;
        }

        if(target is PathPieceViewModel path && path.IsOpen)
        {
            FocusPathBox(path);
            return;
        }

        var stop = FindStopOf(target);

        if(stop != null)
        {
            stop.Focus(NavigationMethod.Tab);
            return;
        }

        if(_page != null && !_page.IsComplete && _page.HasTitle)
        {
            FocusUnfinishedPart();
            return;
        }

        FocusTitle();
    }

    private void FocusRefusedId()
    {
        if(IdBox.IsFocused)
            ClearFocus();

        FocusId();
        AnnounceId(IdLineOfPage());
    }

    private string IdLineOfPage()
    {
        if(_page == null)
            return string.Empty;

        return _page.Head.IdLine;
    }

    private void ClearFocus()
    {
        var top = TopLevel.GetTopLevel(this);

        if(top != null && top.FocusManager != null)
            top.FocusManager.Focus(null);
    }

    private void FocusPathBox(PathPieceViewModel path)
    {
        var top = TopLevel.GetTopLevel(this);

        if(top == null)
            return;

        foreach(var descendant in top.GetVisualDescendants())
        {
            if(descendant is TextBox box && box.IsEffectivelyVisible && ReferenceEquals(box.DataContext, path))
            {
                box.Focus(NavigationMethod.Tab);
                return;
            }
        }
    }

    private InputElement FindStopOf(object target)
    {
        if(target == null)
            return null;

        foreach(var candidate in TabStops())
        {
            if(ReferenceEquals(candidate.DataContext, target))
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// The sentence is not finished: the keyboard goes to the artifact when it is empty, and to the add button of the require clause
    /// otherwise.
    /// </summary>
    private void FocusUnfinishedPart()
    {
        var button = (Button)null;

        if(_page.ArtifactIsEmpty)
        {
            button = ArtifactButton;
        }
        else
        {
            button = FindAddRequirementButton();
        }

        if(button != null)
            button.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// Before a condition or a path is removed: the control the keyboard will go to is the next one of the sentence, or the previous one
    /// when the part removed was the last.
    /// </summary>
    private void KeepNeighbourOf(object removed)
    {
        var stops = TabStops();
        var first = -1;
        var last = -1;

        for(var i = 0; i < stops.Count; i++)
        {
            if(!ReferenceEquals(stops[i].DataContext, removed))
                continue;

            if(first < 0)
                first = i;

            last = i;
        }

        if(first < 0)
        {
            _afterRemoval = null;
            return;
        }

        var after = last + 1;
        var before = first - 1;

        if(after < stops.Count && !Head.IsVisualAncestorOf(stops[after]))
        {
            _afterRemoval = RoleOf(stops, after);
        }
        else if(before >= 0)
        {
            _afterRemoval = RoleOf(stops, before);
        }
        else
        {
            _afterRemoval = null;
        }
    }

    private void FocusNeighbour()
    {
        var target = _afterRemoval;

        _afterRemoval = null;

        if(target == null)
            return;

        // the list was rebuilt: the neighbour's control is looked for after the page has laid out its new one, once more if not yet there
        new NeighbourFocus(this, target).Post();
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_page != null)
        {
            _page.RenameRequested -= FocusTitle;
            _page.Edits.RequireAddFocusRequested -= FocusRequireAdd;
            _page.Head.BlockerFocusRequested -= FocusBlocker;
            _page.Head.IdFixed -= FocusFixedId;
            _page.Edits.RemovalStarting -= KeepNeighbourOf;
            _page.Edits.RemovalDone -= FocusNeighbour;
        }

        _page = DataContext as RulePageViewModel;

        if(_page != null)
        {
            _page.RenameRequested += FocusTitle;
            _page.Edits.RequireAddFocusRequested += FocusRequireAdd;
            _page.Head.BlockerFocusRequested += FocusBlocker;
            _page.Head.IdFixed += FocusFixedId;
            _page.Edits.RemovalStarting += KeepNeighbourOf;
            _page.Edits.RemovalDone += FocusNeighbour;
        }

        Fit();
    }

    private void OnSheetSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Fit();
    }

    private void OnHeadPartSizeChanged(object sender, SizeChangedEventArgs e)
    {
        FitHead();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        FitHead();
    }

    private void OnScrollerScrolled(object sender, ScrollChangedEventArgs e)
    {
        Head.Classes.Set("stuck", Scroller.Offset.Y > 0);
    }

    private void OnTitleTextChanged(object sender, TextChangedEventArgs e)
    {
        FitTitle();
    }

    private void OnLayoutUpdated(object sender, EventArgs e)
    {
        FitTryIt();
        FitIdLine();
    }

    private void OnIdFocusChanged(object sender, RoutedEventArgs e)
    {
        FitIdLine();
    }

    private void OnDraftIdLinePropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
    {
        if(e.Property == IsVisibleProperty)
            FitIdLine();
    }

    private void FocusFixedId(string id)
    {
        IdBox.Focus(NavigationMethod.Tab);
        IdBox.SelectionStart = id.Length;
        IdBox.SelectionEnd = id.Length;
        IdBox.CaretIndex = id.Length;
        AnnounceId($"ID set to {id}");
    }

    private void AnnounceId(string message)
    {
        AutomationProperties.SetName(IdAnnouncement, message);
        ControlAutomationPeer.CreatePeerForElement(IdAnnouncement)
            .RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, message);
    }

    private void FitIdLine()
    {
        if(DraftIdLine.IsVisible)
            DraftIdLine.Margin = new Thickness(LeftGroup.Bounds.X + IdField.Bounds.X, 0, 0, 0);

        IdRefusedRing.IsVisible = IdBox.IsKeyboardFocusWithin && _page != null && _page.Head.HasIdProblem;
    }

    private void OnIdLabelPressed(object sender, PointerPressedEventArgs e)
    {
        if(e.GetCurrentPoint(IdBox).Properties.IsLeftButtonPressed)
            IdBox.Focus(NavigationMethod.Pointer);
    }

    private void OnMoreOpened(object sender, EventArgs e)
    {
        RuleMenu.Focus(NavigationMethod.Directional);
    }

    private void OnRuleMenuKey(object sender, KeyEventArgs e)
    {
        switch(e.Key)
        {
            case Key.Up:
                (RemoveEntry.IsFocused ? DuplicateEntry : RemoveEntry).Focus(NavigationMethod.Directional);
                break;
            case Key.Down:
                (DuplicateEntry.IsFocused ? RemoveEntry : DuplicateEntry).Focus(NavigationMethod.Directional);
                break;
            case Key.Escape:
                MorePopup.IsOpen = false;
                MoreButton.Focus(NavigationMethod.Directional);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Fit()
    {
        var room = Sheet.Bounds.Width - Sheet.Padding.Left - Sheet.Padding.Right;

        if(room > 0)
            SheetContent.Width = Math.Min(ContentMost, room);

        FitTitle();
        FitHead();
    }

    /// <summary>
    /// Try it takes the height the page has left: from its own top to the bottom of the viewport, less the sheet's bottom
    /// padding. A page that is not shown has nothing to fit.
    /// </summary>
    private void FitTryIt()
    {
        if(!IsEffectivelyVisible || Scroller.Viewport.Height <= 0)
            return;

        var top = TryIt.TranslatePoint(new Point(0, 0), Sheet);

        if(top.HasValue)
            TryIt.Fill(Scroller.Viewport.Height - top.Value.Y - Sheet.Padding.Bottom);
    }

    /// <summary>
    /// The text the title is measured by: what it holds, or its placeholder while it is empty.
    /// </summary>
    private string TitleMeasuredText()
    {
        if(!string.IsNullOrEmpty(TitleBox.Text))
            return TitleBox.Text;

        if(TitleBox.PlaceholderText == null)
            return string.Empty;

        return TitleBox.PlaceholderText;
    }

    /// <summary>
    /// The title is as wide as its text and wraps when the text is wider than the page: its width is measured from the text.
    /// </summary>
    private void FitTitle()
    {
        var text = TitleMeasuredText();
        var typeface = new Typeface(TitleBox.FontFamily, TitleBox.FontStyle, TitleBox.FontWeight, TitleBox.FontStretch);
        var measured = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, TitleFontSize, Brushes.Black);
        var most = Math.Max(TitleLeast, SheetContent.Bounds.Width - RenameRoom);

        TitleBox.Width = Math.Clamp(Math.Ceiling(measured.WidthIncludingTrailingWhitespace + (text.Length * TitleLetterSpacing)) + TitleRoom, TitleLeast, most);
    }

    /// <summary>
    /// The head is as wide as the sheet's content and is one row in every state. When what it holds does not fit, first the word of
    /// the switch goes, then the words of the tag and the back button, and their signs stay; then the rule's id is cut short with an
    /// ellipsis, so that it never crowds the controls: the row never wraps.
    /// </summary>
    private void FitHead()
    {
        var room = Math.Min(ContentMost, Head.Bounds.Width - Head.Padding.Left - Head.Padding.Right);

        if(room > 0 && HeadRow.Width != room)
        {
            HeadRow.Width = room;
            return;
        }

        // measuring before the page is in the window would give its buttons a template before the app's styles reach them
        if(!IsLoaded)
            return;

        Head.Classes.Set("tight", false);
        Head.Classes.Set("tighter", false);
        IdText.ClearValue(MaxWidthProperty);

        if(HeadRow.Bounds.Width <= 0 || HeadNeeds() <= HeadRow.Bounds.Width)
            return;

        Head.Classes.Set("tight", true);

        if(HeadNeeds() > HeadRow.Bounds.Width)
            Head.Classes.Set("tighter", true);

        var over = HeadNeeds() - HeadRow.Bounds.Width;

        if(over > 0)
            IdText.MaxWidth = Math.Max(IdLeast, IdText.DesiredSize.Width - over);
    }

    private double HeadNeeds()
    {
        LeftGroup.Measure(Size.Infinity);
        RightGroup.Measure(Size.Infinity);

        return LeftGroup.DesiredSize.Width + RightGroup.DesiredSize.Width + HeadGap;
    }

    private Visual FocusedVisual()
    {
        var top = TopLevel.GetTopLevel(this);

        if(top == null || top.FocusManager == null)
            return null;

        return top.FocusManager.GetFocusedElement() as Visual;
    }

    private bool MoveAlongTabStops(KeyEventArgs e)
    {
        var focused = FocusedVisual();
        var editor = TryIt.Editor;

        if(focused == null || ReferenceEquals(focused, editor.TextArea) || editor.IsVisualAncestorOf(focused))
            return false;

        var stops = TabStops();
        var here = IndexOfStopHolding(stops, focused);
        var next = here + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);

        if(here < 0 || next < 0 || next >= stops.Count)
            return false;

        stops[next].Focus(NavigationMethod.Tab);

        return true;
    }

    private void OnKeyDownTunnel(object sender, KeyEventArgs e)
    {
        if(e.Key == Key.Tab && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0 && MoveAlongTabStops(e))
        {
            e.Handled = true;
            return;
        }

        if(e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Alt && IdBox.IsFocused && _page != null && _page.Head.HasIdProblem)
        {
            _page.Head.UseSuggestedIdCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if(e.Key == Key.F2)
        {
            FocusTitle();
            e.Handled = true;
            return;
        }

        if(!(e.Source is Button button))
            return;

        if(Handle(button, e))
            e.Handled = true;
    }

    private void OnKeyUpTunnel(object sender, KeyEventArgs e)
    {
        if(!(e.Source is Button button) || !(button.DataContext is ConditionViewModel condition))
            return;

        if(e.Key == Key.Space && button.Classes.Contains("comparison") && condition.Descriptor != null && condition.Descriptor.ValueType == PropertyValueType.Boolean)
            e.Handled = true;
    }
}