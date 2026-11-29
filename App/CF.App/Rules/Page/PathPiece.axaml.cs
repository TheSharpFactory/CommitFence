using System;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// One path of the within clause as the page draws it. Its code offers the whole pattern in a tooltip when the token shows less of it.
/// </summary>
internal sealed partial class PathPiece : UserControl
{
    private static string PlainTip { get; } = "Files the rule applies to";

    public PathPiece()
    {
        InitializeComponent();
        Value.ShortenedChanged += ShowWholePattern;
        DataContextChanged += OnPathChanged;
    }

    private void OnPathChanged(object sender, EventArgs e)
    {
        ShowWholePattern();
    }

    private void ShowWholePattern()
    {
        ToolTip.SetTip(PathButton, Value.IsShortened ? Value.WholeText : PlainTip);
    }
}