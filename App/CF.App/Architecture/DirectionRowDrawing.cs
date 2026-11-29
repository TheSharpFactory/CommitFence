using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CF.App.Architecture;

/// <summary>Draws one row on demand and keeps the model the row chooses from.</summary>
internal sealed class DirectionRowDrawing
{
    private readonly DirectionList _list;
    private readonly ArchitectureViewModel _model;
    private readonly DirectionListRow _row;

    public DirectionRowDrawing(DirectionList list, ArchitectureViewModel model, DirectionListRow row)
    {
        _list = list;
        _model = model;
        _row = row;
    }

    public Control Build()
    {
        return _list.Row(_row, OnClick);
    }

    private void OnClick(object sender, RoutedEventArgs args)
    {
        _model.Choose(_row.Name);
    }
}