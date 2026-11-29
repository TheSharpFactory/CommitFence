using Avalonia.Controls;

namespace CF.App.Shell;

/// <summary>
/// One focusable window region and the first control inside it that takes keyboard focus.
/// </summary>
internal sealed class RegionFocusStop
{
    public RegionFocusStop(Control region, Control target)
    {
        Region = region;
        Target = target;
    }

    public Control Region { get; }

    public Control Target { get; }
}