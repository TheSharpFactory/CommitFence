using Avalonia;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// The flow of the tokens of a clause: the items stand in lines as a wrapping panel lays them, a line break when the next item does
/// not fit. An item moves whole to the next line, the add button included; an item is offered a whole line, so it breaks inside itself
/// only when it is wider than a line.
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
        var lines = new List<FlowLine>();
        var line = new FlowLine();
        foreach(var item in items)
        {
            item.Measure(new Size(width, double.PositiveInfinity));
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
