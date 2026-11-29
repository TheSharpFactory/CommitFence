using System;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace CF.App.Rules.Page.Code;

/// <summary>
/// The column at the left of the code: the line numbers, in <c>ink-3</c>, right-aligned with 14 to their right, and on every line
/// of an artifact that breaks the rule the band of <c>diff-del</c>, a bar 3 wide in <c>block</c> at the left edge and its number boxed
/// (<c>block</c> fill, <c>on-block</c> text, radius 5), as the found line is on Review.
/// </summary>
internal sealed class CodeMargin : AbstractMargin
{
    private static double Column { get; } = 44;
    private static double NumbersRoom { get; } = 14;
    private static double BarWidth { get; } = 3;
    private static double BoxLeast { get; } = 24;
    private static double BoxPadding { get; } = 5;
    private static double BoxRadius { get; } = 5;

    private readonly VerdictLines _lines;
    private readonly Typeface _typeface;
    private TextView _watched;

    public CodeMargin(VerdictLines lines, Typeface typeface)
    {
        _lines = lines;
        _typeface = typeface;
        Width = Column;
        PropertyChanged += OnTextViewChanged;
    }

    public override void Render(DrawingContext context)
    {
        var textView = TextView;

        if(textView == null || !textView.VisualLinesValid)
            return;

        var band = ThemeBrushes.Find(this, "diff-del");
        var bar = ThemeBrushes.Find(this, "block");
        var ink = ThemeBrushes.Find(this, "ink-3");
        var onBlock = ThemeBrushes.Find(this, "on-block");
        var strong = new Typeface(_typeface.FontFamily, FontStyle.Normal, FontWeight.SemiBold);

        foreach(var line in textView.VisualLines)
        {
            var number = line.FirstDocumentLine.LineNumber;
            var top = line.VisualTop - textView.VerticalOffset;
            var breaking = _lines.IsBreaking(number);

            if(breaking)
            {
                context.DrawRectangle(band, null, new Rect(0, top, Column, line.Height));
                context.DrawRectangle(bar, null, new Rect(0, top, BarWidth, line.Height));
            }

            var text = new FormattedText(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, breaking ? strong : _typeface, 13, breaking ? onBlock : ink);
            var left = Column - NumbersRoom - text.Width;

            if(breaking)
            {
                var width = Math.Max(BoxLeast, text.Width + (2 * BoxPadding));
                var box = new Rect(Column - NumbersRoom + BoxPadding - width, top + 1, width, line.Height - 2);

                context.DrawRectangle(bar, null, box, BoxRadius, BoxRadius);
                left = box.Right - BoxPadding - text.Width;
            }

            context.DrawText(text, new Point(left, top + ((line.Height - text.Height) / 2)));
        }
    }

    private void OnTextViewChanged(object sender, AvaloniaPropertyChangedEventArgs change)
    {
        if(change.Property == TextViewProperty)
            Watch(TextView);
    }

    private void Watch(TextView textView)
    {
        if(_watched != null)
            _watched.VisualLinesChanged -= OnVisualLinesChanged;

        _watched = textView;
        if(_watched != null)
            _watched.VisualLinesChanged += OnVisualLinesChanged;

        InvalidateVisual();
    }

    private void OnVisualLinesChanged(object sender, EventArgs e)
    {
        InvalidateVisual();
    }
}