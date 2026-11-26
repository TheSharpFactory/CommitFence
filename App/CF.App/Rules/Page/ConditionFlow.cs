using Avalonia;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// The two parts of a condition: its property token, then its comparison with the remove button and "and" after it. They stand on
/// one line when they fit in the room of the line. When they do not, the comparison goes under the property, never anywhere else;
/// only a comparison that is wider than a whole line breaks inside itself, between its values. The remove button and "and" stay on
/// the line of the comparison's last row.
/// </summary>
internal sealed class ConditionFlow : Panel
{
    private const double _gap = 2;
    private const double _lineGap = 8;

    private bool _wrapped;

    protected override Size MeasureOverride(Size availableSize)
    {
        if(Children.Count != 2)
            return default;

        var property = Children[0];
        var tail = Children[1];
        property.Measure(Size.Infinity);
        tail.Measure(Size.Infinity);
        var propertyWidth = property.DesiredSize.Width;
        var gap = tail.DesiredSize.Width > 0 && property.IsVisible ? _gap : 0;
        var oneLine = propertyWidth + gap + tail.DesiredSize.Width;
        _wrapped = oneLine > availableSize.Width;
        if(!_wrapped)
            return new Size(oneLine, Math.Max(property.DesiredSize.Height, tail.DesiredSize.Height));

        tail.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(Math.Max(propertyWidth, tail.DesiredSize.Width), property.DesiredSize.Height + _lineGap + tail.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if(Children.Count != 2)
            return finalSize;

        var property = Children[0];
        var tail = Children[1];
        if(!_wrapped)
        {
            property.Arrange(new Rect(0, 0, property.DesiredSize.Width, finalSize.Height));
            var left = property.DesiredSize.Width + (tail.DesiredSize.Width > 0 ? _gap : 0);
            tail.Arrange(new Rect(left, 0, tail.DesiredSize.Width, finalSize.Height));
            return finalSize;
        }

        property.Arrange(new Rect(0, 0, property.DesiredSize.Width, property.DesiredSize.Height));
        var top = property.DesiredSize.Height + _lineGap;
        tail.Arrange(new Rect(0, top, Math.Min(tail.DesiredSize.Width, finalSize.Width), tail.DesiredSize.Height));
        return finalSize;
    }
}
