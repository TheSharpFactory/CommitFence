using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// Fits one open picker under its token and fits it again whenever the window is resized, until the picker closes and the room it
/// was given at the end of the sheet is taken back.
/// </summary>
internal sealed class PickerFit
{
    private readonly Popup _popup;
    private readonly TopLevel _window;

    public PickerFit(Popup popup, TopLevel window)
    {
        _popup = popup;
        _window = window;
    }

    /// <summary>
    /// Posts the first fit, to run after the layout, and starts to follow the window's size.
    /// </summary>
    public void Start()
    {
        Post();
        _window.PropertyChanged += OnWindowChanged;
        _popup.Closed += OnClosed;
    }

    private void Post()
    {
        Dispatcher.UIThread.Post(Run, DispatcherPriority.Loaded);
    }

    private void Run()
    {
        PickerRoom.Fit(_popup);
    }

    private void OnWindowChanged(object sender, AvaloniaPropertyChangedEventArgs args)
    {
        if(args.Property == Visual.BoundsProperty)
            Post();
    }

    private void OnClosed(object sender, EventArgs args)
    {
        PickerRoom.ReleaseRoomOf(_popup);

        _window.PropertyChanged -= OnWindowChanged;
        _popup.Closed -= OnClosed;
    }
}