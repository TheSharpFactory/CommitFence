using System.Windows.Input;
using Avalonia.Controls;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The button, shown, that runs one command.
/// </summary>
internal sealed class ButtonOfCommand
{
    private readonly ICommand _command;

    public ButtonOfCommand(ICommand command)
    {
        _command = command;
    }

    /// <summary>
    /// Tells whether the button runs the command.
    /// </summary>
    /// <param name="button">The button to look at.</param>
    /// <returns>True when the button is shown and its command is the one given.</returns>
    public bool Matches(Button button)
    {
        return button.IsEffectivelyVisible && ReferenceEquals(button.Command, _command);
    }
}