using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace CF.App.Review;

/// <summary>
/// The count of the clean files and the list it opens, inside its own outlined card. The list shows whole rows only: as many as
/// the window leaves under the card in two panes, at most twelve in one pane. The filter is there only when the list has more
/// files than that.
/// </summary>
internal sealed partial class CleanFilesDisclosure : UserControl
{
    private static double RowHeight { get; } = 28;
    private static double FilterHeight { get; } = 40;
    private static double ClosingHeight { get; } = 30;
    private static double Frame { get; } = 15;
    private static double GapBelow { get; } = 24;
    private static int CappedRows { get; } = 12;
    private static int FewestRows { get; } = 3;

    private static readonly FontFamily _interface = new FontFamily("avares://Avalonia.Fonts.Inter/Assets#Inter, Segoe UI, Helvetica Neue, sans-serif");

    public static readonly StyledProperty<bool> CapRowsProperty =
        AvaloniaProperty.Register<CleanFilesDisclosure, bool>(nameof(CapRows));

    /// <summary>
    /// The face of the query: the code face once something is typed, the interface's own while the field shows its hint.
    /// </summary>
    public static readonly FuncValueConverter<string, FontFamily> QueryFont = new FuncValueConverter<string, FontFamily>(FontForQuery);

    public CleanFilesDisclosure()
    {
        InitializeComponent();
        LayoutUpdated += OnLayoutUpdated;
        Disclosure.TemplateApplied += OnTemplateApplied;
        OpenBody.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// Whether the list is capped at twelve rows (one pane) instead of taking the room the window leaves (two panes).
    /// </summary>
    public bool CapRows
    {
        get { return GetValue(CapRowsProperty); }
        set { SetValue(CapRowsProperty, value); }
    }

    private static FontFamily FontForQuery(string text)
    {
        var app = Application.Current;

        if(string.IsNullOrEmpty(text) || app == null)
            return _interface;

        var code = app.FindResource("code-font") as FontFamily;

        return code == null ? _interface : code;
    }

    private void OnLayoutUpdated(object sender, EventArgs args)
    {
        FitList();
    }

    private ToggleButton FindHeader()
    {
        foreach(var visual in Disclosure.GetVisualDescendants())
        {
            if(visual is ToggleButton header)
                return header;
        }

        return null;
    }

    private void OnTemplateApplied(object sender, TemplateAppliedEventArgs e)
    {
        var header = e.NameScope.Find<ToggleButton>("PART_Header");

        if(header == null)
            return;

        var focus = new CleanFilesFocusRing(header, Ring);

        header.Classes.CollectionChanged += focus.OnHeaderClassesChanged;
    }

    private void FitList()
    {
        if(!(DataContext is CleanFilesViewModel model) || !Disclosure.IsExpanded || !IsEffectivelyVisible)
            return;

        var header = FindHeader();

        if(header == null)
            return;

        var fitsWithout = CappedRows;
        var fitsWith = CappedRows;

        if(!CapRows)
        {
            var window = TopLevel.GetTopLevel(this);
            var bottom = window == null ? null : header.TranslatePoint(new Point(0, header.Bounds.Height), window);

            if(window == null || !bottom.HasValue)
                return;

            var panel = this.FindAncestorOfType<FilesPanel>();
            var transform = panel == null ? null : panel.RenderTransform as TranslateTransform;
            var shift = transform == null ? 0 : transform.Y;
            var room = window.ClientSize.Height - bottom.Value.Y + shift - ClosingHeight - Frame - GapBelow;

            fitsWithout = Math.Max(FewestRows, (int)Math.Floor(room / RowHeight));
            fitsWith = Math.Max(FewestRows, (int)Math.Floor((room - FilterHeight) / RowHeight));
        }

        var isLong = model.Rows.Count > fitsWithout;
        var rows = isLong || model.FilterText.Length > 0 ? fitsWith : fitsWithout;
        var height = rows * RowHeight;

        if(Math.Abs(ListRegion.MaxHeight - height) >= 1)
            ListRegion.MaxHeight = height;

        if(model.ListIsLong != isLong)
            model.ListIsLong = isLong;
    }

    private void OnCollapsing(object sender, RoutedEventArgs e)
    {
        var window = TopLevel.GetTopLevel(this);
        var manager = window == null ? null : window.FocusManager;
        var focused = manager == null ? null : manager.GetFocusedElement() as Visual;

        if(focused == null || !OpenBody.IsVisualAncestorOf(focused))
            return;

        var header = FindHeader();

        if(header != null)
            header.Focus(NavigationMethod.Tab);
    }

    private void OnFilterKey(object sender, KeyEventArgs e)
    {
        if(e.Key != Key.Escape || !(DataContext is CleanFilesViewModel model) || model.FilterText == null || model.FilterText.Length == 0)
            return;

        model.FilterText = string.Empty;
        e.Handled = true;
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if(!(e.Source is ScrollViewer scroller))
            return;

        switch(e.Key)
        {
            case Key.Up:
                scroller.LineUp();
                break;
            case Key.Down:
                scroller.LineDown();
                break;
            case Key.PageUp:
                scroller.PageUp();
                break;
            case Key.PageDown:
                scroller.PageDown();
                break;
            case Key.Home:
                scroller.ScrollToHome();
                break;
            case Key.End:
                scroller.ScrollToEnd();
                break;
            case Key.Escape:
                Disclosure.SetCurrentValue(Expander.IsExpandedProperty, false);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}