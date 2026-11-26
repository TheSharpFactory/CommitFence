using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// One path of the within clause as the page draws it. It has no code of its own: the keys of its token are the page's.
/// </summary>
internal sealed partial class PathPiece : UserControl
{
    public PathPiece()
    {
        InitializeComponent();
    }
}
