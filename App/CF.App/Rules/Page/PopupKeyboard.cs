using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;

namespace CF.App.Rules.Page;

/// <summary>
/// Gives the keyboard back to the token a picker's panel was opened from.
/// </summary>
internal static class PopupKeyboard
{
    public static void GiveBack(Control panel)
    {
        var popup = panel.FindLogicalAncestorOfType<Popup>();

        if(popup == null)
            return;

        var target = popup.PlacementTarget;

        if(target != null)
            target.Focus(NavigationMethod.Directional);
    }
}