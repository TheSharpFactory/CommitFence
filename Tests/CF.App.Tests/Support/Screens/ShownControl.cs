using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The search for any control that is shown.
/// </summary>
internal static class ShownControl
{
    public static bool Matches(Control control)
    {
        return control.IsEffectivelyVisible;
    }
}