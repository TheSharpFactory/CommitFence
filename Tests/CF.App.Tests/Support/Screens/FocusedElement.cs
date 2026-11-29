using Avalonia.Input;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The element that has the keyboard focus in the window of a host, when the window has a focus manager.
/// </summary>
internal static class FocusedElement
{
    public static IInputElement In(ViewHost host)
    {
        var manager = host.Window.FocusManager;

        if(manager == null)
            return null;

        return manager.GetFocusedElement();
    }
}