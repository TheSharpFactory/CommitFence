using Avalonia.Controls;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The line button of one place of a rule, found by the place it is bound to.
/// </summary>
internal sealed class PlaceLineButton
{
    private readonly object _place;

    public PlaceLineButton(object place)
    {
        _place = place;
    }

    /// <summary>
    /// Tells whether the button is the line button of the place.
    /// </summary>
    /// <param name="button">The button to look at.</param>
    /// <returns>True when the button is named PlaceLine and is bound to the place.</returns>
    public bool Matches(Button button)
    {
        return string.CompareOrdinal(button.Name, "PlaceLine") == 0 && ReferenceEquals(button.DataContext, _place);
    }
}