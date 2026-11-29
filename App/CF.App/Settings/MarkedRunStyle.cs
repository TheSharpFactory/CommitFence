using Avalonia.Media;

namespace CF.App.Settings;

/// <summary>
/// The code font family, code font size, and foreground ink used to build runs of marked text.
/// </summary>
internal sealed class MarkedRunStyle
{
    public MarkedRunStyle(FontFamily family, double? size, IBrush ink)
    {
        Family = family;
        Size = size;
        Ink = ink;
    }

    public FontFamily Family { get; }

    public double? Size { get; }

    public IBrush Ink { get; }
}