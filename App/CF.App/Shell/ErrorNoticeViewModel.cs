using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Shell;

/// <summary>
/// The notice of an error nobody expected: the plain words about what failed and where the details are, shown above the update
/// notice until the person dismisses it. The window stays usable while it shows.
/// </summary>
internal sealed partial class ErrorNoticeViewModel : ObservableObject
{
    /// <summary>
    /// The words shown; null while there is nothing to show.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    public partial string Text { get; set; }

    /// <summary>
    /// Whether the notice is on screen.
    /// </summary>
    public bool IsShown
    {
        get { return Text != null; }
    }

    /// <summary>
    /// Shows the words in place of what was shown.
    /// </summary>
    /// <param name="text">The words for the person.</param>
    public void Show(string text)
    {
        Text = text;
    }

    [RelayCommand]
    private void Dismiss()
    {
        Text = null;
    }
}