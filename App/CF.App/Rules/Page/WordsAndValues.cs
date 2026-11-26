using Avalonia;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// The text of a comparison token: the comparison words, then the values. When both fit on one line they stand on it; when they do not,
/// the words keep the first line and the values take the lines under them, breaking between values only when they need to.
/// </summary>
internal sealed class WordsAndValues : Panel
{
    private const double _gap = 5;

    private bool _stacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        if(Children.Count != 2)
            return default;

        var words = Children[0];
        var values = Children[1];
        words.Measure(Size.Infinity);
        values.Measure(Size.Infinity);
        var gap = values.DesiredSize.Width > 0 ? _gap : 0;
        var oneLine = words.DesiredSize.Width + gap + values.DesiredSize.Width;
        _stacked = oneLine > availableSize.Width;
        if(!_stacked)
            return new Size(oneLine, Math.Max(words.DesiredSize.Height, values.DesiredSize.Height));

        values.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(Math.Max(words.DesiredSize.Width, values.DesiredSize.Width), words.DesiredSize.Height + values.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if(Children.Count != 2)
            return finalSize;

        var words = Children[0];
        var values = Children[1];
        if(_stacked)
        {
            words.Arrange(new Rect(0, 0, finalSize.Width, words.DesiredSize.Height));
            values.Arrange(new Rect(0, words.DesiredSize.Height, finalSize.Width, values.DesiredSize.Height));
            return finalSize;
        }

        words.Arrange(new Rect(0, 0, words.DesiredSize.Width, finalSize.Height));
        values.Arrange(new Rect(words.DesiredSize.Width + _gap, 0, Math.Max(0, finalSize.Width - words.DesiredSize.Width - _gap), finalSize.Height));
        return finalSize;
    }
}
