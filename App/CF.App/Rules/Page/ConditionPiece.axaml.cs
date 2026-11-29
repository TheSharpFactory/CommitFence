using System;
using Avalonia.Controls;

namespace CF.App.Rules.Page;

/// <summary>
/// One condition of the sentence as the page draws it. Its code offers the whole value in a tooltip when the token shows less of it;
/// the keys of its tokens are the page's.
/// </summary>
internal sealed partial class ConditionPiece : UserControl
{
    private static string PlainTip { get; } = "Comparison and value";

    public ConditionPiece()
    {
        InitializeComponent();
        Value.ShortenedChanged += ShowWholeValue;
        DataContextChanged += OnConditionChanged;
    }

    private void OnConditionChanged(object sender, EventArgs e)
    {
        ShowWholeValue();
    }

    /// <summary>
    /// The tooltip of the comparison is the comparison and the whole value when the token is showing less, so that the whole value is one
    /// step away.
    /// </summary>
    private void ShowWholeValue()
    {
        var whole = DataContext is ConditionViewModel condition && Value.IsShortened ? $"{condition.ComparisonWord} {Value.WholeText}" : PlainTip;

        ToolTip.SetTip(ComparisonButton, whole);
    }
}