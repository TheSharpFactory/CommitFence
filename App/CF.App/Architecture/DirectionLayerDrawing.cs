using System.Collections.Generic;
using Avalonia.Controls;

namespace CF.App.Architecture;

/// <summary>Draws a layer with its rows when the layer comes into view.</summary>
internal sealed class DirectionLayerDrawing
{
    private readonly DirectionList _list;
    private readonly int _layer;
    private readonly List<DirectionListRow> _rows;

    public DirectionLayerDrawing(DirectionList list, int layer, List<DirectionListRow> rows)
    {
        _list = list;
        _layer = layer;
        _rows = rows;
    }

    public Control Build()
    {
        return _list.Group(_layer, _rows);
    }
}