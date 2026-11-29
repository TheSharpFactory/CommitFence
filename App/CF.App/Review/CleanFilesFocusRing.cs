using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace CF.App.Review;

/// <summary>Shows the disclosure's focus ring while its header has visible keyboard focus.</summary>
internal sealed class CleanFilesFocusRing
{
    private readonly ToggleButton _header;
    private readonly Control _ring;

    public CleanFilesFocusRing(ToggleButton header, Control ring)
    {
        _header = header;
        _ring = ring;
    }

    public void OnHeaderClassesChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
        _ring.IsVisible = _header.Classes.Contains(":focus-visible");
    }
}