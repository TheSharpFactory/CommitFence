using Avalonia.Automation;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The search for a button that is shown, is the main one of its place and has a given automation name.
/// </summary>
internal sealed class MainButtonNamed
{
    private readonly string _name;

    public MainButtonNamed(string name)
    {
        _name = name;
    }

    /// <summary>
    /// Tells whether the button is that button.
    /// </summary>
    /// <param name="button">The button to look at.</param>
    /// <returns>True when the button is shown, has the main style class and is named as the screen reader says.</returns>
    public bool Matches(Button button)
    {
        return button.IsEffectivelyVisible && button.Classes.Contains("main") && string.CompareOrdinal(AutomationProperties.GetName(button), _name) == 0;
    }
}