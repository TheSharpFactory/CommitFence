using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;

namespace CF.App.Rules.Page;

/// <summary>
/// The flow of the tokens of a clause: the items stand in lines as a wrapping panel lays them, a line break when the next item does
/// not fit. An item moves whole to the next line; an item is offered a whole line, so it breaks inside itself only when it is wider than
/// a line. The add button never takes a line of its own: it belongs to the last condition's unbreakable group, after its remove button,
/// and when that line cannot hold it, it stands in the keyword's column, under the keyword and right-aligned, level with the last line.
/// </summary>
internal sealed class TokenFlow : Panel
{
    public static readonly StyledProperty<double> ItemSpacingProperty = AvaloniaProperty.Register<TokenFlow, double>(nameof(ItemSpacing), 8);

    public static readonly StyledProperty<double> LineSpacingProperty = AvaloniaProperty.Register<TokenFlow, double>(nameof(LineSpacing), 8);

    public static readonly StyledProperty<double> KeywordGapProperty = AvaloniaProperty.Register<TokenFlow, double>(nameof(KeywordGap), 12);

    static TokenFlow()
    {
        AffectsMeasure<TokenFlow>(ItemSpacingProperty, LineSpacingProperty, KeywordGapProperty);
    }

    /// <summary>
    /// The room between the keyword's column and the flow: an add button that stands in the keyword's column ends this far left of the flow.
    /// </summary>
    public double KeywordGap
    {
        get
        {
            return GetValue(KeywordGapProperty);
        }
        set
        {
            SetValue(KeywordGapProperty, value);
        }
    }

    /// <summary>
    /// The room between two items of a line.
    /// </summary>
    public double ItemSpacing
    {
        get
        {
            return GetValue(ItemSpacingProperty);
        }
        set
        {
            SetValue(ItemSpacingProperty, value);
        }
    }

    /// <summary>
    /// The room between two lines.
    /// </summary>
    public double LineSpacing
    {
        get
        {
            return GetValue(LineSpacingProperty);
        }
        set
        {
            SetValue(LineSpacingProperty, value);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var flow = Flow(availableSize.Width);
        var width = flow.Lines.Count == 0 ? 0 : flow.Lines.Max(line => line.Width);
        var height = flow.Lines.Sum(line => line.Height) + (LineSpacing * Math.Max(0, flow.Lines.Count - 1));
        if(flow.Outside is { } outside && flow.Lines.Count == 1)
            height += LineSpacing + outside.DesiredSize.Height;

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var flow = Flow(finalSize.Width);
        var top = 0.0;
        var lastTop = 0.0;
        foreach(var line in flow.Lines)
        {
            var left = 0.0;
            foreach(var item in line.Items)
            {
                item.Arrange(new Rect(left, top, item.DesiredSize.Width, line.Height));
                left += item.DesiredSize.Width + ItemSpacing;
            }

            lastTop = top;
            top += line.Height + LineSpacing;
        }

        if(flow.Outside is { } outside)
            ArrangeInKeywordColumn(outside, flow.Lines, lastTop);

        return finalSize;
    }

    /// <summary>
    /// An add button that did not fit its line stands in the keyword's column, level with the bottom of the last line; when there is
    /// only one line, the keyword is on it, so the button stands under it.
    /// </summary>
    private void ArrangeInKeywordColumn(Control add, List<FlowLine> lines, double lastTop)
    {
        var size = add.DesiredSize;
        var top = lines.Count > 1 ? lastTop + lines[^1].Height - size.Height : lines[0].Height + LineSpacing;
        add.Arrange(new Rect(-KeywordGap - size.Width, top, size.Width, size.Height));
    }

    private FlowResult Flow(double width)
    {
        var items = Children.Where(child => child.IsVisible).ToList();
        var add = items.Count >= 2 && IsAdd(items[^1]) && IsCondition(items[^2]) ? items[^1] : null;
        if(add != null)
        {
            items.RemoveAt(items.Count - 1);
            add.Measure(new Size(width, double.PositiveInfinity));
        }

        var lines = new List<FlowLine>();
        var line = new FlowLine();
        var joined = false;
        foreach(var item in items)
        {
            item.Measure(new Size(width, double.PositiveInfinity));
            var size = item.DesiredSize;
            joined = add != null && ReferenceEquals(item, items[^1]) && size.Width + ItemSpacing + add.DesiredSize.Width <= width;
            var needed = joined ? size.Width + ItemSpacing + add!.DesiredSize.Width : size.Width;
            if(line.Items.Count > 0 && line.Width + ItemSpacing + needed > width)
            {
                lines.Add(line);
                line = new FlowLine();
            }

            line.Add(item, size, ItemSpacing);
            if(joined)
                line.Add(add!, add!.DesiredSize, ItemSpacing);
        }

        if(line.Items.Count > 0)
            lines.Add(line);

        return new FlowResult(lines, add != null && !joined ? add : null);
    }

    private static bool IsAdd(Control item)
    {
        return ItemOf(item) is ITokenAdd;
    }

    private static bool IsCondition(Control item)
    {
        return ItemOf(item) is ConditionViewModel or PathPieceViewModel;
    }

    private static object? ItemOf(Control item)
    {
        return item is ContentPresenter { Content: { } content } ? content : item.DataContext;
    }

    private sealed record FlowResult(List<FlowLine> Lines, Control? Outside);

    private sealed class FlowLine
    {
        public List<Control> Items { get; } = new List<Control>();

        public double Width { get; private set; }

        public double Height { get; private set; }

        public void Add(Control item, Size size, double spacing)
        {
            Width += (Items.Count > 0 ? spacing : 0) + size.Width;
            Height = Math.Max(Height, size.Height);
            Items.Add(item);
        }
    }
}
