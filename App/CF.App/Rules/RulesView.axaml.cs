using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.App.Doctor;
using CF.App.Parts;
using CF.App.Review;
using CF.App.Rules.Page;

namespace CF.App.Rules;

/// <summary>
/// The Rules screen. Its code does what only a view can: the widths of its two columns, which page is drawn, the keys of the
/// search field and of the page (Esc and Alt+Left go back in one pane), and opening the settings file in the program the
/// system uses for it.
/// </summary>
internal sealed partial class RulesView : UserControl
{
    private static double RailWidth { get; } = 88;

    private static double TwoPanesFrom { get; } = 1304;

    private static double ListLeftOver { get; } = 784;

    private static double ListLeast { get; } = 540;

    private static double ListMost { get; } = 656;

    private static int PagesKept { get; } = 8;

    private static double BlockMiddleAt { get; } = 0.4;

    private static double BlockTopLeast { get; } = 32;

    private static string OpenFileName { get; } = "Open file";

    private static readonly TimeSpan _settleTime = TimeSpan.FromMilliseconds(150);

    private readonly List<RulePageViewModel> _recent = new List<RulePageViewModel>();
    private readonly DispatcherTimer _buildTimer = new DispatcherTimer { Interval = _settleTime };
    private RulesViewModel _model;
    private FileRulePageView _filePageView;
    private bool _warmed;
    private RulePageViewModel _lastCurrent;
    private long _lastCurrentTime;
    private GroupHeadingViewModel _stuck;
    private double _windowWidth = 1440;

    public RulesView()
    {
        InitializeComponent();
        _buildTimer.Tick += OnBuildTimerTick;
        DataContextChanged += OnDataContextChanged;
        SizeChanged += OnSizeChanged;
        PagePane.SizeChanged += OnPlacementSizeChanged;
        NoRuleBlock.SizeChanged += OnPlacementSizeChanged;
        Rows.OpenRequested += OnOpenRequested;
        Rows.AddHandler(ScrollViewer.ScrollChangedEvent, OnRowsScrolled);
        Rows.GotFocus += OnRowsGotFocus;
        ListColumn.AddHandler(KeyDownEvent, OnListColumnKeyDown, RoutingStrategies.Tunnel);
        PagePane.AddHandler(KeyDownEvent, OnPageKeyDown, RoutingStrategies.Bubble);
    }

    /// <summary>
    /// The number of controls the pages of the rules have made so far: every control under the page host. It does not grow
    /// when a rule is chosen again.
    /// </summary>
    public int PageControlCount
    {
        get
        {
            return CountBelow(PageHost);
        }
    }

    /// <summary>
    /// The group heading that is drawn over the top of the list because its own place has scrolled out of view, or nothing.
    /// </summary>
    public GroupHeadingViewModel StuckHeading
    {
        get
        {
            if(StickyHeading.IsVisible)
                return _stuck;

            return null;
        }
    }

    /// <summary>
    /// Puts the keyboard in the search field (Ctrl+F).
    /// </summary>
    public void FocusSearch()
    {
        Search.Focus();
        Search.SelectAll();
    }

    /// <summary>
    /// The view of the page that is drawn now, or nothing.
    /// </summary>
    public RulePageView ShownPage()
    {
        foreach(var view in PageViews())
        {
            if(view.IsVisible)
                return view;
        }

        return null;
    }

    /// <summary>
    /// The view of the page of a rule of .editorconfig when it is drawn, or nothing.
    /// </summary>
    public FileRulePageView ShownFilePage()
    {
        if(_filePageView != null && _filePageView.IsVisible)
            return _filePageView;

        return null;
    }

    public LineTipBounds LineTipVerticalBounds(Control viewport, double linkTop, double viewportHeight)
    {
        var top = 0.0;

        if(StickyHeading.IsVisible)
        {
            var below = StickyHeading.TranslatePoint(new Point(0, StickyHeading.Bounds.Height), viewport);

            if(below.HasValue)
                top = below.Value.Y;
        }

        var bottom = viewportHeight;

        foreach(var container in Rows.GetRealizedContainers())
        {
            if(!(container.DataContext is GroupHeadingViewModel))
                continue;

            var origin = container.TranslatePoint(default, viewport);

            if(!origin.HasValue)
                continue;

            if(origin.Value.Y <= linkTop)
            {
                top = Math.Max(top, origin.Value.Y + container.Bounds.Height);
            }
            else
            {
                bottom = Math.Min(bottom, origin.Value.Y);
            }
        }

        return new LineTipBounds(top + 4, bottom - 4);
    }

    private static int CountBelow(Visual parent)
    {
        var count = 0;

        foreach(var child in parent.GetVisualChildren())
        {
            count += 1 + CountBelow(child);
        }

        return count;
    }

    private static GridLength ListColumnWidth(bool twoPanes, bool pageOver, double listWidth)
    {
        if(twoPanes)
            return new GridLength(listWidth);

        if(pageOver)
            return new GridLength(0);

        return new GridLength(1, GridUnitType.Star);
    }

    private static GridLength PageColumnWidth(bool twoPanes, bool pageOver)
    {
        if(twoPanes || pageOver)
            return new GridLength(1, GridUnitType.Star);

        return new GridLength(0);
    }

    /// <summary>
    /// Whether a property that changed on the model changes which column is drawn.
    /// </summary>
    private static bool ChangesLayout(string propertyName)
    {
        return propertyName == nameof(RulesViewModel.ShowsPage)
            || propertyName == nameof(RulesViewModel.ShowsFilePage)
            || propertyName == nameof(RulesViewModel.CurrentPage)
            || propertyName == nameof(RulesViewModel.IsOnePane);
    }

    private static bool IsFilterPart(Visual from)
    {
        if(from is SegmentedList || from is ListBoxItem)
            return true;

        return from is Control control && control.Parent is SegmentedList;
    }

    /// <summary>
    /// The views of the pages that the page host holds, in their order. It is a copy, so a view can be taken out while it is read.
    /// </summary>
    private List<RulePageView> PageViews()
    {
        var views = new List<RulePageView>();

        foreach(var child in PageHost.Children)
        {
            if(child is RulePageView view)
                views.Add(view);
        }

        return views;
    }

    private bool HasViewOf(RulePageViewModel page)
    {
        foreach(var view in PageViews())
        {
            if(ReferenceEquals(view.DataContext, page))
                return true;
        }

        return false;
    }

    private void ReleaseView(RulePageView view)
    {
        view.DataContext = null;
        PageHost.Children.Remove(view);
    }

    private void OnBuildTimerTick(object sender, EventArgs e)
    {
        _buildTimer.Stop();
        ShowCurrentPage();
    }

    private void OnPlacementSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaceNoRuleBlock();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _windowWidth = e.NewSize.Width + RailWidth;
        ApplyLayout();
    }

    /// <summary>
    /// Two panes from 1304 wide: the list column is the window's width less 784, never under 540 and never over 656. Under
    /// 1304 the window shows one pane: the list, or, once a rule is opened, its page over the list.
    /// </summary>
    private void ApplyLayout()
    {
        var twoPanes = _windowWidth >= TwoPanesFrom;

        if(_model != null)
            _model.IsOnePane = !twoPanes;

        var pageOver = !twoPanes && _model != null && _model.ShowsPage;
        var listWidth = Math.Clamp(_windowWidth - ListLeftOver, ListLeast, ListMost);

        Columns.ColumnDefinitions[0].Width = ListColumnWidth(twoPanes, pageOver, listWidth);
        Columns.ColumnDefinitions[1].Width = PageColumnWidth(twoPanes, pageOver);
        ListColumn.IsVisible = twoPanes || !pageOver;
        PagePane.IsVisible = twoPanes || pageOver;
        ShowCurrentPage();
    }

    /// <summary>
    /// Shows the page of the rule that is open. A rule's page is made the first time it is shown and kept, so choosing
    /// another rule hides one page and shows another and builds nothing.
    /// </summary>
    private void ShowCurrentPage()
    {
        if(_model == null)
            return;

        LetGoOfLostPages();

        var current = _model.CurrentPage;
        var shows = _model.ShowsPage;
        var made = current != null && HasViewOf(current);

        if(current != null && shows && !made && ChangedJustBefore(current))
        {
            HideEveryPage();
            _buildTimer.Stop();
            _buildTimer.Start();
            ShowFilePage();
            return;
        }

        if(current != null && shows && !made)
            AddPageView(current);

        foreach(var view in PageViews())
        {
            view.IsVisible = shows && ReferenceEquals(view.DataContext, current);
            view.SetOnePane(_model.IsOnePane);
        }

        LetGoOfOldPages(current);
        ShowFilePage();
    }

    /// <summary>
    /// A page of a rule that is gone from the list is let go of.
    /// </summary>
    private void LetGoOfLostPages()
    {
        foreach(var view in PageViews())
        {
            if(view.DataContext is RulePageViewModel page && !_model.Holds(page))
                ReleaseView(view);
        }
    }

    private void HideEveryPage()
    {
        foreach(var view in PageViews())
        {
            view.IsVisible = false;
        }
    }

    /// <summary>
    /// Whether the open rule changed less than a moment ago (a key held down, say): the page of a rule that has none yet is then
    /// not made for each rule that goes by, but once the choice has stayed for a moment.
    /// </summary>
    private bool ChangedJustBefore(RulePageViewModel current)
    {
        var now = Environment.TickCount64;

        if(ReferenceEquals(current, _lastCurrent))
            return false;

        var fast = now - _lastCurrentTime < _settleTime.TotalMilliseconds;

        _lastCurrent = current;
        _lastCurrentTime = now;

        return fast;
    }

    /// <summary>
    /// A page is a view of some 300 controls with a code editor in it, and a team can have hundreds of rules: only the pages
    /// of the rules opened last are kept as views (the rule's own state, edits included, is kept in its page model and
    /// comes back with the view). The measurement of 400 team rules held 130,000 controls and 1.7 GB when every page was kept.
    /// </summary>
    private void LetGoOfOldPages(RulePageViewModel current)
    {
        if(current != null)
        {
            _recent.Remove(current);
            _recent.Add(current);
        }

        while(_recent.Count > PagesKept)
        {
            var oldest = _recent[0];

            _recent.RemoveAt(0);

            foreach(var view in PageViews())
            {
                if(ReferenceEquals(view.DataContext, oldest))
                    ReleaseView(view);
            }
        }
    }

    /// <summary>
    /// The page of a rule of .editorconfig is one view, made the first time one is chosen and bound to whichever file rule is
    /// chosen after that.
    /// </summary>
    private void ShowFilePage()
    {
        if(_model == null)
            return;

        if(_model.ShowsFilePage && _filePageView == null)
        {
            _filePageView = new FileRulePageView { DataContext = _model.FileRules.Page, IsVisible = false };
            PageHost.Children.Add(_filePageView);
        }

        if(_filePageView == null)
            return;

        _filePageView.IsVisible = _model.ShowsFilePage;
        _filePageView.SetOnePane(_model.IsOnePane);
    }

    private void AddPageView(RulePageViewModel page)
    {
        var view = new RulePageView { DataContext = page };

        PageHost.Children.Add(view);

        if(page.IsDraft)
            Dispatcher.UIThread.Post(view.FocusId, DispatcherPriority.Loaded);
    }

    private void OnDataContextChanged(object sender, EventArgs e)
    {
        if(_model != null)
            Unsubscribe(_model);

        _model = DataContext as RulesViewModel;

        if(_model != null)
        {
            Subscribe(_model);
            _windowWidth = Bounds.Width + RailWidth;
            ApplyLayout();
        }
    }

    private void Subscribe(RulesViewModel model)
    {
        model.Setup.Clipboard = new TopLevelClipboard(this);
        model.OpenFileRequested += OnOpenFileRequested;
        model.FileRules.OpenLineRequested += OnOpenLineRequested;
        model.PropertyChanged += OnModelPropertyChanged;
        model.Setup.PropertyChanged += OnSetupPropertyChanged;
        model.Items.CollectionChanged += OnItemsChanged;
        model.FileRulesArrived += WarmUp;
        model.DraftSaved += OnDraftSaved;
        model.Setup.SettingsAppeared += OnSettingsAppeared;
    }

    private void Unsubscribe(RulesViewModel model)
    {
        model.OpenFileRequested -= OnOpenFileRequested;
        model.FileRules.OpenLineRequested -= OnOpenLineRequested;
        model.PropertyChanged -= OnModelPropertyChanged;
        model.Setup.PropertyChanged -= OnSetupPropertyChanged;
        model.Items.CollectionChanged -= OnItemsChanged;
        model.FileRulesArrived -= WarmUp;
        model.DraftSaved -= OnDraftSaved;
        model.Setup.SettingsAppeared -= OnSettingsAppeared;
    }

    private void OnDraftSaved(TeamRuleRowViewModel row)
    {
        var reveal = new SavedRowReveal(Rows, row);

        Dispatcher.UIThread.Post(reveal.Run, DispatcherPriority.Loaded);
    }

    private void OnModelPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if(ChangesLayout(e.PropertyName))
            ApplyLayout();
    }

    private void OnSetupPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if(_model == null)
            return;

        if(e.PropertyName == nameof(RulesSetupViewModel.SetupConfirmation) && _model.Setup.SetupConfirmation != null)
            Dispatcher.UIThread.Post(ShowSetupConfirmation, DispatcherPriority.Loaded);

        if(e.PropertyName == nameof(RulesSetupViewModel.SetupError) && _model.Setup.SetupError != null)
            Dispatcher.UIThread.Post(AnnounceSetupError, DispatcherPriority.Loaded);
    }

    private void ShowSetupConfirmation()
    {
        if(_model == null)
            return;

        var message = _model.Setup.SetupConfirmation;

        if(message == null)
            return;

        NewRuleButton.Focus(NavigationMethod.Tab);

        var confirmation = FindSetupMessage<TextBlock>(message);

        if(confirmation != null)
            ControlAutomationPeer.CreatePeerForElement(confirmation).RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, message);
    }

    private void OnSettingsAppeared()
    {
        var focus = new TabFocus(NewRuleButton);

        Dispatcher.UIThread.Post(focus.Run, DispatcherPriority.Loaded);
    }

    private void AnnounceSetupError()
    {
        if(_model == null)
            return;

        var message = _model.Setup.SetupError;

        if(message == null)
            return;

        var error = FindSetupMessage<DoctorTextBlock>(message);

        if(error != null)
            ControlAutomationPeer.CreatePeerForElement(error).RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, message);
    }

    private T FindSetupMessage<T>(string message)
        where T : Control
    {
        foreach(var descendant in this.GetVisualDescendants())
        {
            if(descendant is T text && text.IsEffectivelyVisible && AutomationProperties.GetName(text) == message)
                return text;
        }

        return null;
    }

    private ILauncher FindLauncher()
    {
        var topLevel = TopLevel.GetTopLevel(this);

        if(topLevel == null)
            return null;

        return topLevel.Launcher;
    }

    private async void OnOpenLineRequested(string path, int line)
    {
        var launcher = FindLauncher();

        if(launcher != null)
            await SourceFileLauncher.OpenAsync(launcher, path, line);
    }

    private async void OnOpenFileRequested(string path)
    {
        var launcher = FindLauncher();

        if(launcher != null)
            await launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    /// <summary>
    /// A rule was opened from the list. In one pane its page comes over the list; in two panes, Enter puts the keyboard in the
    /// title of the page that is already beside the list.
    /// </summary>
    private void OnOpenRequested(bool byKeyboard)
    {
        if(_model == null)
            return;

        if(_model.IsOnePane)
        {
            _model.OpenSelectedRule();
            Dispatcher.UIThread.Post(FocusShownPageEntry, DispatcherPriority.Loaded);
            return;
        }

        if(byKeyboard)
            Dispatcher.UIThread.Post(FocusShownPageTitle, DispatcherPriority.Loaded);
    }

    private void FocusShownPageEntry()
    {
        var filePage = ShownFilePage();

        if(filePage != null)
        {
            filePage.FocusEntry();
            return;
        }

        var page = ShownPage();

        if(page != null)
            page.FocusEntry();
    }

    private void FocusShownPageTitle()
    {
        var filePage = ShownFilePage();

        if(filePage != null)
        {
            filePage.FocusEntry();
            return;
        }

        var page = ShownPage();

        if(page != null)
            page.FocusTitle();
    }

    /// <summary>
    /// "Open file" is the stop between the filter and the list. Its button is in
    /// the heading, which is inside the list; so when Tab brings the keyboard from the filter into the list and the heading of
    /// .editorconfig is in view, the keyboard goes to that button first.
    /// </summary>
    private void OnRowsGotFocus(object sender, FocusChangedEventArgs e)
    {
        if(!CameFromFilter(e))
            return;

        var open = ButtonAfterFilter();

        if(open == null)
            return;

        var focus = new TabFocus(open);

        Dispatcher.UIThread.Post(focus.Run, DispatcherPriority.Input);
    }

    /// <summary>
    /// Whether the keyboard came into the list by Tab from the filter above it.
    /// </summary>
    private bool CameFromFilter(FocusChangedEventArgs e)
    {
        if(e.NavigationMethod != NavigationMethod.Tab)
            return false;

        var from = e.OldFocusedElement as Visual;

        if(from == null || Rows.IsVisualAncestorOf(from) || !ListColumn.IsVisualAncestorOf(from))
            return false;

        return IsFilterPart(from);
    }

    /// <summary>
    /// The button the keyboard goes to first when it comes into the list: the one of the setup line, else "Open file".
    /// </summary>
    private Button ButtonAfterFilter()
    {
        var setup = SetupLineButton();

        if(setup != null)
            return setup;

        return OpenFileButton();
    }

    private BusyButton SetupLineButton()
    {
        foreach(var descendant in Rows.GetVisualDescendants())
        {
            if(descendant is BusyButton button && button.IsEffectivelyVisible && IsInView(button))
                return button;
        }

        return null;
    }

    private Button OpenFileButton()
    {
        foreach(var descendant in Rows.GetVisualDescendants())
        {
            if(descendant is Button button && button.IsEffectivelyVisible && AutomationProperties.GetName(button) == OpenFileName && IsInView(button))
                return button;
        }

        return null;
    }

    private bool IsInView(Control control)
    {
        var point = control.TranslatePoint(default, Rows);

        if(!point.HasValue)
            return false;

        var top = point.Value.Y;

        return top >= 0 && top + control.Bounds.Height <= Rows.Bounds.Height;
    }

    private void FocusFilter()
    {
        foreach(var descendant in ListColumn.GetVisualDescendants())
        {
            if(descendant is SegmentedList filter)
            {
                FocusChosenItem(filter);
                return;
            }
        }
    }

    /// <summary>
    /// Puts the keyboard on the choice of the filter that is selected, or on its first one.
    /// </summary>
    private static void FocusChosenItem(SegmentedList filter)
    {
        var first = (ListBoxItem)null;

        foreach(var descendant in filter.GetVisualDescendants())
        {
            if(!(descendant is ListBoxItem item))
                continue;

            if(item.IsSelected)
            {
                item.Focus(NavigationMethod.Tab);
                return;
            }

            if(first == null)
                first = item;
        }

        if(first != null)
            first.Focus(NavigationMethod.Tab);
    }

    /// <summary>
    /// Tab on "Open file" goes on to the list, Shift+Tab on it or on the list goes back to the filter.
    /// </summary>
    private void OnListColumnKeyDown(object sender, KeyEventArgs e)
    {
        if(e.Key != Key.Tab || !(e.Source is Control source) || !Rows.IsVisualAncestorOf(source))
            return;

        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var onOpenFile = source is Button openButton && AutomationProperties.GetName(openButton) == OpenFileName;
        var setup = SetupLineButton();
        var onSetup = ReferenceEquals(source, setup);
        var onCopy = source is Button copyButton && copyButton.DataContext is CopyButtonViewModel;

        if(!onOpenFile && !onSetup && !onCopy && !(shift && source is ListBoxItem))
            return;

        e.Handled = true;

        if(shift)
        {
            if(onSetup || setup == null || !setup.Focus(NavigationMethod.Tab))
                FocusFilter();

            return;
        }

        if(onSetup && (FocusCopyStarter() || FocusOpenFileButton()))
            return;

        if(!onCopy || !FocusOpenFileButton())
            Rows.FocusEntry(NavigationMethod.Tab);
    }

    private bool FocusOpenFileButton()
    {
        var button = OpenFileButton();

        return button != null && button.Focus(NavigationMethod.Tab);
    }

    private bool FocusCopyStarter()
    {
        foreach(var descendant in Rows.GetVisualDescendants())
        {
            if(descendant is Button button && button.IsEffectivelyVisible && button.DataContext is CopyButtonViewModel)
                return button.Focus(NavigationMethod.Tab);
        }

        return false;
    }

    /// <summary>
    /// Builds, once and out of sight, what the first scroll into the second group and the first choice of a rule of the file
    /// would otherwise build while a frame waits (about 100 ms each): the held copy of a heading and the page of a file rule.
    /// Both are shown for one layout pass inside this one job and hidden again before anything is drawn.
    /// </summary>
    private void WarmUp()
    {
        if(_model == null || _warmed)
            return;

        _warmed = true;

        var heading = FirstHeading();

        if(heading != null)
        {
            StickyHeading.Content = heading;
            StickyHeading.IsVisible = true;
            StickyHeading.UpdateLayout();
            StickyHeading.IsVisible = false;
            StickyHeading.Content = null;
        }

        if(_filePageView == null)
        {
            _filePageView = new FileRulePageView { DataContext = _model.FileRules.Page, IsVisible = true };
            PageHost.Children.Add(_filePageView);
            _filePageView.UpdateLayout();
            _filePageView.IsVisible = false;
        }
    }

    private GroupHeadingViewModel FirstHeading()
    {
        foreach(var item in _model.Items)
        {
            if(item is GroupHeadingViewModel heading)
                return heading;
        }

        return null;
    }

    private void OnItemsChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(UpdateStickyHeading, DispatcherPriority.Loaded);
    }

    private void OnRowsScrolled(object sender, ScrollChangedEventArgs e)
    {
        UpdateStickyHeading();
    }

    /// <summary>
    /// Keeps the heading of the group whose rules are at the top of the list in view: when that heading's own place has
    /// scrolled out, a copy of it is drawn over the top of the list, and the next group's heading pushes it out as it arrives.
    /// </summary>
    private void UpdateStickyHeading()
    {
        var owner = Rows.TopGroupHeading(out var nextTop);

        if(owner == null)
        {
            StickyHeading.IsVisible = false;
            return;
        }

        if(!ReferenceEquals(_stuck, owner))
        {
            _stuck = owner;
            StickyHeading.Content = owner;
        }

        StickyHeading.Margin = new Thickness(8, Math.Min(0, nextTop - RuleListBox.HeadingHeight), 24, 0);
        StickyHeading.IsVisible = true;
    }

    private void OnPageKeyDown(object sender, KeyEventArgs e)
    {
        var back = e.Key == Key.Escape || (e.Key == Key.Left && e.KeyModifiers.HasFlag(KeyModifiers.Alt));

        if(_model == null || e.Handled || !back || !_model.IsOnePane)
            return;

        _model.BackCommand.Execute(null);
        Rows.FocusEntry(NavigationMethod.Directional);
        e.Handled = true;
    }

    /// <summary>
    /// Puts the block that says there is no rule to open across the page pane, its middle at 40 percent of the pane's visible height and
    /// its top at least 32 below the pane's top.
    /// </summary>
    private void PlaceNoRuleBlock()
    {
        var pane = NoRuleBlock.Parent as Control;

        if(pane == null || pane.Bounds.Height <= 0 || NoRuleBlock.Bounds.Height <= 0)
            return;

        var top = Math.Max(BlockTopLeast, (pane.Bounds.Height * BlockMiddleAt) - (NoRuleBlock.Bounds.Height / 2));

        if(Math.Abs(NoRuleBlock.Margin.Top - top) > 0.5)
            NoRuleBlock.Margin = new Thickness(32, top, 32, 0);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if(_model == null)
            return;

        if(e.Key == Key.Down)
        {
            if(_model.SelectedItem == null)
                _model.SelectedItem = FirstTeamRow();

            Rows.FocusEntry(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if(e.Key == Key.Escape)
        {
            if(_model.HasSearchText)
            {
                _model.SearchText = string.Empty;
            }
            else
            {
                Rows.FocusEntry(NavigationMethod.Directional);
            }

            e.Handled = true;
        }
    }

    private RuleListItemViewModel FirstTeamRow()
    {
        foreach(var item in _model.Items)
        {
            if(item is TeamRuleRowViewModel)
                return item;
        }

        return null;
    }
}