using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The search for any control at all, shown or not: the first of its type is the one found.
/// </summary>
internal static class AnyControl
{
    public static bool Matches(Control control)
    {
        return true;
    }
}