using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using CF.App.Rules.Page.Code;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>Draws the thirty-day chart and gives it one keyboard stop.</summary>
internal sealed class DashboardChart : Control
{
    private const double _gutter = 40;
    private const double _labels = 28;
    private const double _plotHeight = 240;
    private const int _maximumIndividualReviews = 20;
    private const string _boxesCaption = "Each box is one review";
    private const string _blocksCaption = "Each block is a day's reviews of one kind";
    private static readonly FontFeatureCollection _tabularNumbers = FontFeatureCollection.Parse("+tnum");

    public static readonly StyledProperty<IReadOnlyList<StatsDay>> DaysProperty =
        AvaloniaProperty.Register<DashboardChart, IReadOnlyList<StatsDay>>(nameof(Days), []);

    public static readonly StyledProperty<int> SelectedDayProperty =
        AvaloniaProperty.Register<DashboardChart, int>(nameof(SelectedDay));

    static DashboardChart()
    {
        AffectsMeasure<DashboardChart>(DaysProperty);
        AffectsRender<DashboardChart>(DaysProperty, SelectedDayProperty);
    }

    public DashboardChart()
    {
        Focusable = true;
        FocusAdorner = null;
        LostFocus += (_, _) => SetKeyboardFocus(false);
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    private FontFamily _labelFamily = FontFamily.Default;
    private double _labelSize;
    private bool _keyboardFocus;

    public event Action<int>? DayChosen;

    public bool KeyboardFocus { get { return _keyboardFocus; } }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if(!this.TryFindResource("type-meta", out var resource) || resource is not ControlTheme theme)
            return;

        foreach(var setter in theme.Setters.OfType<Setter>())
        {
            if(setter.Property == TextBlock.FontFamilyProperty && setter.Value is FontFamily family)
                _labelFamily = family;
            else if(setter.Property == TextBlock.FontSizeProperty && setter.Value is double size)
                _labelSize = size;
        }
    }

    public IReadOnlyList<StatsDay> Days
    {
        get { return GetValue(DaysProperty); }
        set { SetValue(DaysProperty, value); }
    }

    public int SelectedDay
    {
        get { return GetValue(SelectedDayProperty); }
        set { SetValue(SelectedDayProperty, value); }
    }

    public static long ScaleTop(IReadOnlyList<StatsDay> days)
    {
        var fourth = days.Select(day => day.Total).OrderDescending().Skip(3).FirstOrDefault();
        var interval = fourth <= 15 ? 5L : 10L;
        return Math.Max(10, ((fourth + interval - 1) / interval) * interval);
    }

    public static int TickInterval(long top)
    {
        return top <= 15 ? 5 : 10;
    }

    public static string ScaleLabel(long top)
    {
        return top > _maximumIndividualReviews ? _blocksCaption : _boxesCaption;
    }

    public static string CapLabel(StatsDay day, long top)
    {
        return day.Total > top ? "+" + (day.Total - top).ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    public static IEnumerable<StatsReviewCount> VisibleCounts(StatsDay day, long top)
    {
        foreach(var count in day.Counts())
        {
            if(top <= 0)
                yield break;

            var visible = (int)Math.Min(top, count.Count);
            yield return count with { Count = visible };
            top -= visible;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(0, PlotTop(ScaleTop(Days)) + _plotHeight + _labels);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        SetKeyboardFocus(e.NavigationMethod != NavigationMethod.Pointer);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(Days.Count == 0 || e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))
            return;

        SetKeyboardFocus(true);
        DayChosen?.Invoke(Math.Clamp(DayForKey(e.Key), 0, Days.Count - 1));
        e.Handled = true;
    }

    /// <summary>The day a key moves to: Left and Right one day, Home the first, End the last.</summary>
    private int DayForKey(Key key)
    {
        if(key == Key.Left)
            return SelectedDay - 1;

        if(key == Key.Right)
            return SelectedDay + 1;

        return key == Key.Home ? 0 : Days.Count - 1;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var x = e.GetPosition(this).X;
        if(Days.Count == 0 || x < _gutter || Bounds.Width <= _gutter || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        Focus(NavigationMethod.Pointer);
        SetKeyboardFocus(false);
        var day = (int)((x - _gutter) * Days.Count / (Bounds.Width - _gutter));
        DayChosen?.Invoke(Math.Min(day, Days.Count - 1));
        e.Handled = true;
    }

    private void SetKeyboardFocus(bool keyboard)
    {
        _keyboardFocus = keyboard;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if(Days.Count == 0 || Bounds.Width <= _gutter)
            return;

        context.DrawRectangle(ThemeBrushes.Find(this, "page"), null, new Rect(Bounds.Size));
        var top = ScaleTop(Days);
        var plotTop = PlotTop(top);
        var baseline = plotTop + _plotHeight;
        var step = _plotHeight / top;
        var column = (Bounds.Width - _gutter) / Days.Count;
        var boxWidth = Math.Clamp(column - 6, 10, 26);
        var selected = Math.Clamp(SelectedDay, 0, Days.Count - 1);
        var interval = TickInterval(top);
        for(var tick = (long)interval; tick <= top; tick += interval)
            DrawAxis(context, tick, baseline - (tick * step), "line");

        Label(context, ScaleLabel(top) + ". Click a day, or use Left and Right, for its numbers.",
            Bounds.Width, 18, "ink-2", TextAlignment.Right);
        var left = _gutter + ((column - boxWidth) / 2);
        DrawSelection(context, left + (selected * column), boxWidth, baseline, step, Math.Min(Math.Max(1, Days[selected].Total), top));

        for(var day = 0; day < Days.Count; day++)
        {
            var x = left + (day * column);
            var data = Days[day];
            DrawDay(context, data, x, baseline, boxWidth, step, top);
            var cap = CapLabel(data, top);
            if(cap.Length != 0)
                Label(context, cap, x + (boxWidth / 2), plotTop - 10, "ink", TextAlignment.Center, FontWeight.SemiBold);

            DrawDate(context, day, selected, x, boxWidth, baseline + 22);
        }

        DrawAxis(context, 0, baseline, "line-strong");
    }

    private double PlotTop(long top)
    {
        return Days.Any(day => day.Total > top) ? 48 : 30;
    }

    private void DrawSelection(DrawingContext context, double x, double width, double baseline, double step, long count)
    {
        var thickness = KeyboardFocus ? 2.0 : 1.0;
        var inset = thickness / 2;
        var height = Math.Max(4, (count * step) - 1);
        var pen = new Pen(ThemeBrushes.Find(this, KeyboardFocus ? "focus" : "ink-3"), thickness);
        context.DrawRectangle(ThemeBrushes.Find(this, "hover"), pen,
            new Rect(x - 3 + inset, baseline - height + inset, width + 6 - thickness, height - thickness), 7 - inset, 7 - inset);
    }

    private void DrawDay(DrawingContext context, StatsDay day, double x, double baseline, double width, double step, long top)
    {
        var bottom = baseline;
        foreach(var group in VisibleCounts(day, top))
        {
            var ink = ReviewMark.InkOf(this, group.Kind);
            if(top > _maximumIndividualReviews)
            {
                var band = group.Count * step;
                var height = Math.Max(4, band - 4);
                ReviewMark.Draw(context, new Rect(x, bottom - height, width, height), group.Kind, ink, false);
                bottom -= band;
            }
            else
            {
                var boxHeight = step - 4;
                for(var i = 0; i < group.Count; i++)
                {
                    ReviewMark.Draw(context, new Rect(x, bottom - boxHeight, width, boxHeight), group.Kind, ink, boxHeight >= 12);
                    bottom -= step;
                }
            }
        }
    }

    private void DrawDate(DrawingContext context, int day, int selected, double x, double width, double baseline)
    {
        if(day == Days.Count - 1)
        {
            Label(context, "Today", x + width, baseline, "ink", TextAlignment.Right, FontWeight.SemiBold);
            return;
        }

        var date = Days[day].Date;
        if(day == selected)
            Label(context, date.ToString("d MMM", CultureInfo.InvariantCulture), x + (width / 2), baseline, "ink", TextAlignment.Center, FontWeight.SemiBold);
        else if(day < Days.Count - 3 && Math.Abs(day - selected) > 2 && date.DayOfWeek == DayOfWeek.Monday)
            Label(context, date.ToString("d MMM", CultureInfo.InvariantCulture), x, baseline, "ink-3", TextAlignment.Left);
    }

    private void DrawAxis(DrawingContext context, long value, double y, string line)
    {
        context.DrawRectangle(ThemeBrushes.Find(this, line), null, new Rect(_gutter, y, Bounds.Width - _gutter, 1));
        Label(context, value.ToString(CultureInfo.InvariantCulture), _gutter - 12, y + 5, "ink-3", TextAlignment.Right);
    }

    private void Label(DrawingContext context, string label, double x, double baseline, string token, TextAlignment alignment, FontWeight weight = FontWeight.Normal)
    {
        if(_labelSize <= 0)
            return;

        var type = new Typeface(_labelFamily, weight: weight);
        using var text = new TextLayout(label, type, _labelSize, ThemeBrushes.Find(this, token), fontFeatures: _tabularNumbers);
        var left = x;
        if(alignment == TextAlignment.Right)
            left = x - text.Width;
        else if(alignment == TextAlignment.Center)
            left = x - (text.Width / 2);

        text.Draw(context, new Point(left, baseline - text.TextLines[0].Baseline));
    }
}
