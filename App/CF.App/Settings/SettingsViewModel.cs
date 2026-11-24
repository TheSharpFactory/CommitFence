using CF.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Settings;

/// <summary>
/// The Settings screen: empty for now, in the frame of the five screens. F5 is its "again", which does nothing yet.
/// </summary>
internal sealed partial class SettingsViewModel : ObservableObject, IScreenModel
{
    /// <summary>
    /// Asked for when "What's new" in the update notice opens this screen: the screen scrolls to the version row.
    /// </summary>
    public event Action? VersionRevealRequested;

    /// <summary>
    /// Whether the notes of the version are shown under the version row.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowsNotes { get; set; }

    /// <summary>
    /// Shows the notes of the version and asks the screen to bring its version row into view.
    /// </summary>
    public void ShowVersionNotes()
    {
        ShowsNotes = true;
        VersionRevealRequested?.Invoke();
    }

    [RelayCommand]
    private static void Again()
    {
    }
}
