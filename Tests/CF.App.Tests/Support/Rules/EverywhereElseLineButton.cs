using Avalonia.Controls;
using CF.App.Rules;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The line button, shown, of the place that stands for everywhere else and whose line reads as the text given.
/// </summary>
internal sealed class EverywhereElseLineButton
{
    private readonly string _lineText;

    public EverywhereElseLineButton(string lineText)
    {
        _lineText = lineText;
    }

    /// <summary>
    /// Tells whether the button is that line button.
    /// </summary>
    /// <param name="button">The button to look at.</param>
    /// <returns>True when the button is shown, is named PlaceLine and belongs to the place everywhere else on that line.</returns>
    public bool Matches(Button button)
    {
        if(string.CompareOrdinal(button.Name, "PlaceLine") != 0 || !button.IsEffectivelyVisible)
            return false;

        if(button.DataContext is FileRowPlace place)
            return place.IsEverywhereElse && string.CompareOrdinal(place.LineText, _lineText) == 0;

        return false;
    }
}