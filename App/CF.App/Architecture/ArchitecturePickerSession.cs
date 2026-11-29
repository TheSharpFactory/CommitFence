using System.ComponentModel;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using CF.App.Rules.Page;

namespace CF.App.Architecture;

/// <summary>Closes the popup with its picker and returns focus to the anchor on selection.</summary>
internal sealed class ArchitecturePickerSession
{
    private readonly PickerViewModel _picker;
    private readonly Popup _popup;
    private readonly ArchitecturePickerRequest _request;

    public ArchitecturePickerSession(PickerViewModel picker, Popup popup, ArchitecturePickerRequest request)
    {
        _picker = picker;
        _popup = popup;
        _request = request;
    }

    public void Connect()
    {
        _picker.PropertyChanged += OnPickerChanged;
        _picker.Chosen += OnChosen;
    }

    private void OnPickerChanged(object sender, PropertyChangedEventArgs args)
    {
        if(string.CompareOrdinal(args.PropertyName, nameof(PickerViewModel.IsOpen)) == 0 && !_picker.IsOpen)
            _popup.IsOpen = false;
    }

    private void OnChosen(PickerEntryViewModel entry)
    {
        _request.Button.Focus(NavigationMethod.Directional);
        _request.Choose(entry.Key);
    }
}