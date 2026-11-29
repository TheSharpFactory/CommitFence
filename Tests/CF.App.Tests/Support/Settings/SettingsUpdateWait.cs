using Avalonia.Controls;
using Avalonia.VisualTree;
using CF.App.Settings;

namespace CF.App.Tests.Support.Settings;

/// <summary>
/// What a test of the Settings screen waits for from the check for updates, and the search for its button.
/// </summary>
internal sealed class SettingsUpdateWait
{
    private readonly ShellHost _shell;
    private readonly ViewHost _host;

    public SettingsUpdateWait(ShellHost shell, ViewHost host)
    {
        _shell = shell;
        _host = host;
    }

    public bool CheckFinished()
    {
        return _shell.Updater.Checks == 1 && UpdateIsIdle();
    }

    public bool UpdateIsIdle()
    {
        return _shell.Model.Updates.IsIdle;
    }

    public bool NotesAndUpdateButtonAreReady()
    {
        return _shell.Model.Settings.Notes.Lines.Count > 0 && _host.Find<Button>(IsVisibleUpdateButton) != null;
    }

    public static bool IsVisibleUpdateButton(Button button)
    {
        return string.CompareOrdinal(button.Name, "UpdateNowButton") == 0 && button.IsEffectivelyVisible && button.FindAncestorOfType<SettingsView>() != null;
    }
}