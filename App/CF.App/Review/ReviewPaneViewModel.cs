using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// How the Files panel of the Review screen stands: beside the sheet in two panes, where its rows are always listed, or inside
/// the sheet in one pane, where they are listed once "Show" is pressed.
/// </summary>
internal sealed partial class ReviewPaneViewModel : ObservableObject
{
    private readonly ReviewViewModel _model;

    public ReviewPaneViewModel(ReviewViewModel model)
    {
        _model = model;
        PropertyChanged += OnChanged;
    }

    /// <summary>
    /// Whether the window is narrow enough for one pane, with the panel inside the sheet.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListed), nameof(ToggleText), nameof(ToggleName))]
    public partial bool IsOnePane { get; set; }

    /// <summary>
    /// Whether "Show" was pressed, so that the panel's rows are listed in one pane too.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListed), nameof(ToggleText), nameof(ToggleName))]
    public partial bool IsOpen { get; set; }

    /// <summary>
    /// Whether the panel's rows are listed: always in two panes, and in one pane once "Show" is pressed.
    /// </summary>
    public bool IsListed
    {
        get
        {
            return !IsOnePane || IsOpen;
        }
    }

    public string ToggleText
    {
        get
        {
            if(IsOpen)
                return "Hide";

            return "Show";
        }
    }

    /// <summary>
    /// The name a screen reader says for the button that shows or hides the files of the review chosen.
    /// </summary>
    public string ToggleName
    {
        get
        {
            var scope = CleanFilesViewModel.ScopeName(_model.ChosenKind, "this push");

            return $"{ToggleText} the files of {scope}";
        }
    }

    /// <summary>
    /// Says that the name of the button may have changed, since the review chosen changed.
    /// </summary>
    public void RefreshName()
    {
        OnPropertyChanged(nameof(ToggleName));
    }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
    }

    /// <summary>
    /// Makes the list the page shows match the files when the panel moves or opens: the rows that stay are kept (and so are their
    /// controls), the others come and go.
    /// </summary>
    private void OnChanged(object sender, PropertyChangedEventArgs e)
    {
        if(IsPanelPlace(e.PropertyName))
            _model.SyncItems();
    }

    private static bool IsPanelPlace(string propertyName)
    {
        if(string.Equals(propertyName, nameof(IsOnePane), StringComparison.Ordinal))
            return true;

        return string.Equals(propertyName, nameof(IsOpen), StringComparison.Ordinal);
    }
}