using Avalonia;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// Marks the item that ends a clause's flow, the add button: it stays on the row of the last token, so the token before it is given
/// the room that the button takes.
/// </summary>
internal interface IFlowTail
{
}

/// <summary>
/// The flow of the tokens of a clause: the items stand in lines as a wrapping panel lays them, a line break when the next item does
/// not fit. The item that ends the flow (<see cref="IFlowTail" />) is measured first and the item before it is offered the line less
/// the room of the end item, so the add button is never pushed to a line of its own by the last token.
/// </summary>
internal sealed class TokenFlow : Panel
{
    public static readonly StyledProperty<double> ItemSpacingProperty = AvaloniaProperty.Register<TokenFlow, double>(nameof(ItemSpacing), 8);

    public static readonly StyledProperty<double> LineSpacingProperty = AvaloniaProperty.Register<TokenFlow, double>(nameof(LineSpacing), 8);

    static TokenFlow()
    {
        AffectsMeasure<TokenFlow>(ItemSpacingProperty, LineSpacingProperty);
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
        var lines = Flow(availableSize.Width);
        var width = lines.Count == 0 ? 0 : lines.Max(line => line.Width);
        var height = lines.Sum(line => line.Height) + (LineSpacing * Math.Max(0, lines.Count - 1));
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var top = 0.0;
        foreach(var line in Flow(finalSize.Width))
        {
            var left = 0.0;
            foreach(var item in line.Items)
            {
                item.Arrange(new Rect(left, top, item.DesiredSize.Width, line.Height));
                left += item.DesiredSize.Width + ItemSpacing;
            }

            top += line.Height + LineSpacing;
        }

        return finalSize;
    }

    private List<FlowLine> Flow(double width)
    {
        var items = Children.Where(child => child.IsVisible).ToList();
        var tailRoom = MeasureTail(items, width);
        var lines = new List<FlowLine>();
        var line = new FlowLine();
        for(var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var isBeforeTail = tailRoom > 0 && index == items.Count - 2;
            if(index < items.Count - 1 || tailRoom == 0)
                item.Measure(new Size(isBeforeTail ? Math.Max(0, width - tailRoom) : width, double.PositiveInfinity));

            var size = item.DesiredSize;
            if(line.Items.Count > 0 && line.Width + ItemSpacing + size.Width > width)
            {
                lines.Add(line);
                line = new FlowLine();
            }

            line.Add(item, size, ItemSpacing);
        }

        if(line.Items.Count > 0)
            lines.Add(line);

        return lines;
    }

    /// <summary>
    /// Measures the end item when there is one after another item, and says how much of a line it and its spacing take.
    /// </summary>
    private double MeasureTail(List<Control> items, double width)
    {
        if(items.Count < 2 || items[^1].DataContext is not IFlowTail)
            return 0;

        items[^1].Measure(new Size(width, double.PositiveInfinity));
        return items[^1].DesiredSize.Width + ItemSpacing;
    }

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
