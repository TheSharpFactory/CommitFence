using System;
using Avalonia;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace CF.App.Rules.Page.Code;

/// <summary>
/// Draws the caret in <c>ink</c>, 2 wide. The editor's own caret is a
/// hair of half a pixel and has no setting for it, so that one is drawn transparent and this one is drawn in its place, 16 high
/// in the middle of the row blinking while the code has the keyboard.
/// </summary>
internal sealed class CaretRenderer : IBackgroundRenderer
{
    private static double Width { get; } = 2;
    private static double Height { get; } = 16;
    private static readonly TimeSpan _blink = TimeSpan.FromMilliseconds(530);

    private readonly TextArea _area;
    private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = _blink };
    private bool _shown = true;

    public CaretRenderer(TextArea area)
    {
        _area = area;
        _timer.Tick += OnTick;
        _area.GotFocus += OnGotFocus;
        _area.LostFocus += OnLostFocus;
        _area.Caret.PositionChanged += OnCaretMoved;
    }

    public KnownLayer Layer
    {
        get
        {
            return KnownLayer.Caret;
        }
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if(!_area.IsFocused || !_shown || !textView.VisualLinesValid)
            return;

        var rectangle = _area.Caret.CalculateCaretRectangle();

        drawingContext.DrawRectangle(ThemeBrushes.Find(textView, "ink"), null, new Rect(rectangle.X, rectangle.Y + ((rectangle.Height - Height) / 2), Width, Height));
    }

    private void OnTick(object sender, EventArgs e)
    {
        Flip();
    }

    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        Restart();
    }

    private void OnLostFocus(object sender, RoutedEventArgs e)
    {
        Stop();
    }

    private void OnCaretMoved(object sender, EventArgs e)
    {
        Restart();
    }

    private void Flip()
    {
        _shown = !_shown;
        _area.TextView.InvalidateLayer(KnownLayer.Caret);
    }

    private void Restart()
    {
        _shown = true;
        _timer.Stop();
        _timer.Start();
        _area.TextView.InvalidateLayer(KnownLayer.Caret);
    }

    private void Stop()
    {
        _timer.Stop();
        _shown = true;
        _area.TextView.InvalidateLayer(KnownLayer.Caret);
    }
}