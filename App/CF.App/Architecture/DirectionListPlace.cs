using System;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace CF.App.Architecture;

/// <summary>An empty place of the estimated height, filled when it comes near the viewport.</summary>
internal sealed class DirectionListPlace : Border
{
    private static double Near { get; } = 800;

    private Func<Control> _make;
    private bool _queued;

    public DirectionListPlace(Func<Control> make, double height)
    {
        _make = make;
        Height = height;
        EffectiveViewportChanged += OnViewport;
    }

    public void Make()
    {
        if(_make == null)
            return;

        var make = _make;

        _make = null;
        ClearValue(HeightProperty);
        Child = make();
    }

    private void OnViewport(object sender, EffectiveViewportChangedEventArgs args)
    {
        var viewport = args.EffectiveViewport;

        if(_make == null || _queued || viewport.Width <= 0 || viewport.Height <= 0 || viewport.Bottom < -Near || viewport.Top > Bounds.Height + Near)
            return;

        _queued = true;
        Dispatcher.UIThread.Post(Make, DispatcherPriority.Loaded);
    }
}