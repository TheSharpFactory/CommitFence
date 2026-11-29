using Avalonia.Media;

namespace CF.App.Doctor;

/// <summary>
/// The font family and font size read from the design's code style.
/// </summary>
internal sealed class DoctorCodeStyle
{
    public DoctorCodeStyle(FontFamily family, double? size)
    {
        Family = family;
        Size = size;
    }

    public FontFamily Family { get; }

    public double? Size { get; }
}