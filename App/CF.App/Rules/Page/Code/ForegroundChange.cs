using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace CF.App.Rules.Page.Code;

/// <summary>
/// One colour to put on the text of a piece of a line: the editor calls <see cref="Apply" /> for each element of the piece.
/// </summary>
internal sealed class ForegroundChange
{
    private readonly IBrush _brush;

    public ForegroundChange(IBrush brush)
    {
        _brush = brush;
    }

    public void Apply(VisualLineElement element)
    {
        element.TextRunProperties.SetForegroundBrush(_brush);
    }
}