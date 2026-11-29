using System.Globalization;
using Avalonia.Media;

namespace CF.App.Rules;

/// <summary>
/// How wide a text is when it is drawn in one typeface at one size. Its method is the measure the value shortening is given.
/// </summary>
internal sealed class TextWidth
{
    private readonly Typeface _typeface;
    private readonly double _size;

    public TextWidth(Typeface typeface, double size)
    {
        _typeface = typeface;
        _size = size;
    }

    public double Of(string value)
    {
        return new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, _typeface, _size, null).WidthIncludingTrailingWhitespace;
    }
}