using System;
using Avalonia;
using Avalonia.Controls;

namespace CF.App.Architecture;

/// <summary>Centres the chosen button after the scroll viewer has measured the diagram.</summary>
internal sealed class DiagramModuleScroll
{
    private readonly Canvas _canvas;
    private readonly ScrollViewer _scroll;
    private readonly Button _button;

    public DiagramModuleScroll(Canvas canvas, ScrollViewer scroll, Button button)
    {
        _canvas = canvas;
        _scroll = scroll;
        _button = button;
    }

    public void Centre()
    {
        if(_button.Parent != _canvas)
            return;

        var offset = Canvas.GetLeft(_button) + (_button.Width / 2) - (_scroll.Viewport.Width / 2);

        _scroll.Offset = new Vector(Math.Clamp(offset, 0, Math.Max(0, _scroll.Extent.Width - _scroll.Viewport.Width)), 0);
        _button.BringIntoView();
    }
}