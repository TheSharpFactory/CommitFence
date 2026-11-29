using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using CF.App.Rules.Page.Code;
using CF.Core.Services;

namespace CF.App.Dashboard;

/// <summary>Draws the thirty-day chart and gives it one keyboard stop.</summary>
internal sealed class DashboardChart : Control
{
    private static double Gutter { get; } = ChartFrame.Gutter;
    private static readonly FontFeatureCollection _tabularNumbers = FontFeatureCollection.Parse("+tnum");

    public static readonly StyledProperty<IReadOnlyList<StatsDay>> DaysProperty =
        AvaloniaProperty.Register<DashboardChart, IReadOnlyList<StatsDay>>(nameof(Days), Array.Empty<StatsDay>());

    public static readonly StyledProperty<int> SelectedDayProperty =
        AvaloniaProperty.Register<DashboardChart, int>(nameof(SelectedDay));

    public static readonly StyledProperty<bool> TwoColumnsProperty =
        AvaloniaProperty.Register<DashboardChart, bool>(nameof(TwoColumns));

    static DashboardChart()
    {
        AffectsMeasure<DashboardChart>(DaysProperty, TwoColumnsProperty);
        AffectsRender<DashboardChart>(DaysProperty, SelectedDayProperty, TwoColumnsProperty);
    }

    public DashboardChart()
    {
        Focusable = true;
        FocusAdorner = null;
        LostFocus += OnChartLostFocus;
        ActualThemeVariantChanged += OnThemeVariantChanged;
    }

    private FontFamily _labelFamily = FontFamily.Default;
    private double _labelSize;
    private int _captionLines = 1;

    public event Action<int> DayChosen;

    public bool KeyboardFocus { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if(!ResourceNodeExtensions.TryFindResource(this, "type-meta", out var resource))
            return;

        var theme = resource as ControlTheme;

        if(theme == null)
            return;

        foreach(var item in theme.Setters)
        {
            if(!(item is Setter setter))
                continue;

            if(setter.Property == TextBlock.FontFamilyProperty && setter.Value is FontFamily family)
            {
                _labelFamily = family;
            }
            else if(setter.Property == TextBlock.FontSizeProperty && setter.Value is double size)
            {
                _labelSize = size;
            }
        }
    }

    private void OnChartLostFocus(object sender, RoutedEventArgs e)
    {
        SetKeyboardFocus(false);
    }

    private void OnThemeVariantChanged(object sender, EventArgs e)
    {
        InvalidateVisual();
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

    /// <summary>Whether the screen has two columns, which gives the scale more height.</summary>
    public bool TwoColumns
    {
        get { return GetValue(TwoColumnsProperty); }
        set { SetValue(TwoColumnsProperty, value); }
    }

    private double ScaleHeight { get { return DashboardChartLayout.ScaleHeight(TwoColumns); } }

    protected override Size MeasureOverride(Size availableSize)
    {
        _captionLines = CaptionLines(availableSize.Width);
        return new Size(0, PlotTop(DashboardChartLayout.ScaleTop(Days)) + ScaleHeight + DashboardChartLayout.LabelsHeight);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        SetKeyboardFocus(e.NavigationMethod != NavigationMethod.Pointer);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if(Days.Count == 0 || !IsNavigationKey(e.Key))
            return;

        SetKeyboardFocus(true);
        if(DayChosen != null)
            DayChosen(Math.Clamp(DayForKey(e.Key), 0, Days.Count - 1));

        e.Handled = true;
    }

    private static bool IsNavigationKey(Key key)
    {
        return key == Key.Left || key == Key.Right || key == Key.Home || key == Key.End;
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

        if(Days.Count == 0 || x < Gutter || Bounds.Width <= Gutter || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        Focus(NavigationMethod.Pointer);
        SetKeyboardFocus(false);
        var day = (int)((x - Gutter) * Days.Count / (Bounds.Width - Gutter));

        if(DayChosen != null)
            DayChosen(Math.Min(day, Days.Count - 1));

        e.Handled = true;
    }

    private void SetKeyboardFocus(bool keyboard)
    {
        KeyboardFocus = keyboard;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if(Days.Count == 0 || Bounds.Width <= Gutter)
            return;

        context.DrawRectangle(ThemeBrushes.Find(this, "page"), null, new Rect(Bounds.Size));
        var top = DashboardChartLayout.ScaleTop(Days);
        var baseline = PlotTop(top) + ScaleHeight;
        var step = ScaleHeight / top;
        var frame = new ChartFrame(Bounds.Width, Days.Count);
        var selected = Math.Clamp(SelectedDay, 0, Days.Count - 1);
        var plot = new ChartPlot(context, frame, baseline, top);

        foreach(var tick in DashboardChartLayout.AxisLines(top))
        {
            DrawAxis(context, tick, baseline - (tick * step), "line");
        }

        DrawCaption(context, top);
        DrawSelection(plot, selected);
        for(var i = 0; i < Days.Count; i++)
        {
            DrawDay(plot, i);
        }

        foreach(var total in DashboardChartLayout.TotalLabels(Days, top, frame, StrongWidth))
        {
            var topLine = baseline - ScaleHeight;

            Label(context, total, topLine - 10);
            if(total.Anchor.HasValue)
            {
                var labelCentre = total.Left + (StrongWidth(total.Text) / 2);
                var pen = new Pen(ThemeBrushes.Find(this, "ink-3"), 1);

                context.DrawLine(pen, new Point(labelCentre, topLine - 6), new Point(total.Anchor.Value, topLine + 4));
            }
        }

        foreach(var date in DashboardChartLayout.DateLabels(Days, selected, frame, StrongWidth))
        {
            Label(context, date, baseline + 22);
        }

        DrawAxis(context, 0, baseline, "line-strong");
    }

    private double PlotTop(long top)
    {
        return DashboardChartLayout.SpaceAbove(HasDayAbove(top), _captionLines);
    }

    private bool HasDayAbove(long top)
    {
        foreach(var day in Days)
        {
            if(day.Total > top)
                return true;
        }

        return false;
    }

    private int CaptionLines(double width)
    {
        if(_labelSize <= 0 || double.IsInfinity(width) || width <= 0 || Days.Count == 0)
            return 1;

        using(var text = CaptionLayout(DashboardChartLayout.ScaleTop(Days), width))
        {
            return Math.Max(1, text.TextLines.Count);
        }
    }

    private TextLayout CaptionLayout(long top, double width)
    {
        var type = new Typeface(_labelFamily);
        var caption = DashboardChartLayout.ScaleLabel(top) + DashboardChartLayout.CaptionTail;

        return new TextLayout(caption, type, _labelSize, ThemeBrushes.Find(this, "ink-2"), TextAlignment.Right,
            TextWrapping.Wrap, maxWidth: width, lineHeight: DashboardChartLayout.CaptionLine, fontFeatures: _tabularNumbers);
    }

    /// <summary>The chart's own line, right-aligned at the chart's right edge; it wraps when the chart is narrower than it.</summary>
    private void DrawCaption(DrawingContext context, long top)
    {
        if(_labelSize <= 0)
            return;

        using(var text = CaptionLayout(top, Bounds.Width))
        {
            text.Draw(context, new Point(0, DashboardChartLayout.CaptionLine - text.TextLines[0].Baseline));
        }
    }

    private double StrongWidth(string label)
    {
        if(_labelSize <= 0)
            return 0;

        using(var text = new TextLayout(label, new Typeface(_labelFamily, weight: FontWeight.SemiBold), _labelSize, null, fontFeatures: _tabularNumbers))
        {
            return text.Width;
        }
    }

    private void DrawSelection(ChartPlot plot, int selected)
    {
        var x = plot.Frame.BoxLeft(selected);
        var width = plot.Frame.Box;
        var columnHeight = DashboardChartLayout.ColumnHeight(Days[selected], plot.Top, ScaleHeight);
        var thickness = KeyboardFocus ? 2.0 : 1.0;
        var inset = thickness / 2;
        var height = Math.Max(4, columnHeight + 3);
        var pen = new Pen(ThemeBrushes.Find(this, KeyboardFocus ? "focus" : "ink-3"), thickness);

        plot.Context.DrawRectangle(ThemeBrushes.Find(this, "hover"), pen,
            new Rect(x - 3 + inset, plot.Baseline - height + inset, width + 6 - thickness, height - thickness), 7 - inset, 7 - inset);
    }

    private void DrawDay(ChartPlot plot, int index)
    {
        var day = Days[index];
        var x = plot.Frame.BoxLeft(index);
        var width = plot.Frame.Box;
        var bottom = plot.Baseline;

        if(DashboardChartLayout.UsesBlocks(plot.Top))
        {
            foreach(var block in DashboardChartLayout.BlocksOf(day, plot.Top, ScaleHeight))
            {
                ReviewMark.Draw(new ReviewMarkRequest
                {
                    Context = plot.Context,
                    Box = new Rect(x, bottom - block.Height, width, block.Height),
                    Kind = block.Kind,
                    Ink = ReviewMark.InkOf(this, block.Kind)
                });
                bottom -= block.Height + 4;
            }

            return;
        }

        var step = ScaleHeight / plot.Top;

        foreach(var group in DashboardChartLayout.BoxesOf(day, plot.Top))
        {
            var ink = ReviewMark.InkOf(this, group.Kind);

            for(var i = 0; i < group.Count; i++)
            {
                ReviewMark.Draw(new ReviewMarkRequest
                {
                    Context = plot.Context,
                    Box = new Rect(x, bottom - (step - 4), width, step - 4),
                    Kind = group.Kind,
                    Ink = ink
                });
                bottom -= step;
            }
        }
    }

    private void DrawAxis(DrawingContext context, long value, double y, string line)
    {
        context.DrawRectangle(ThemeBrushes.Find(this, line), null, new Rect(Gutter, y, Bounds.Width - Gutter, 1));
        DrawText(context, new ChartTextRequest
        {
            Text = value.ToString(CultureInfo.InvariantCulture),
            X = Gutter - 12,
            Baseline = y + 5,
            Token = "ink-3",
            Alignment = TextAlignment.Right
        });
    }

    private void Label(DrawingContext context, ChartLabel label, double baseline)
    {
        DrawText(context, new ChartTextRequest
        {
            Text = label.Text,
            X = label.Left,
            Baseline = baseline,
            Token = label.Strong ? "ink" : "ink-3",
            Alignment = TextAlignment.Left,
            Weight = label.Strong ? FontWeight.SemiBold : FontWeight.Normal
        });
    }

    private void DrawText(DrawingContext context, ChartTextRequest request)
    {
        if(_labelSize <= 0)
            return;

        var type = new Typeface(_labelFamily, weight: request.Weight);

        using(var text = new TextLayout(request.Text, type, _labelSize, ThemeBrushes.Find(this, request.Token), fontFeatures: _tabularNumbers))
        {
            var left = request.Alignment == TextAlignment.Right ? request.X - text.Width : request.X;

            text.Draw(context, new Point(left, request.Baseline - text.TextLines[0].Baseline));
        }
    }
}