using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace CF.App.Review;

internal sealed partial class CleanFilesDisclosure : UserControl
{
    public static readonly StyledProperty<bool> ScrollInPlaceProperty =
        AvaloniaProperty.Register<CleanFilesDisclosure, bool>(nameof(ScrollInPlace));

    public CleanFilesDisclosure()
    {
        InitializeComponent();
        LayoutUpdated += (_, _) => FitListToWindow();
        ListRegion.AddHandler(KeyDownEvent, OnListKey, RoutingStrategies.Tunnel);
    }

    public bool ScrollInPlace
    {
        get { return GetValue(ScrollInPlaceProperty); }
        set { SetValue(ScrollInPlaceProperty, value); }
    }

    private ToggleButton? Header
    {
        get { return Disclosure.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault(); }
    }

    private void FitListToWindow()
    {
        if(!ScrollInPlace || !Disclosure.IsExpanded || !IsEffectivelyVisible || Header is not { } header)
            return;

        var window = TopLevel.GetTopLevel(this);
        var bottom = window == null ? null : header.TranslatePoint(new Point(0, header.Bounds.Height), window);
        if(window != null && bottom is { } position)
        {
            var shift = (this.FindAncestorOfType<FilesPanel>()?.RenderTransform as TranslateTransform)?.Y ?? 0;
            var available = Math.Max(26, window.ClientSize.Height - position.Y + shift - 12);
            if(Math.Abs(ListRegion.MaxHeight - available) >= 1)
                ListRegion.MaxHeight = available;
        }
    }

    private void OnCollapsing(object? sender, RoutedEventArgs e)
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        if(focused != null && ListRegion.IsVisualAncestorOf(focused))
            Header?.Focus(NavigationMethod.Tab);
    }

    private void OnListKey(object? sender, KeyEventArgs e)
    {
        if(e.Source is not ScrollViewer scroller)
            return;

        switch(e.Key)
        {
            case Key.Up:
                scroller.LineUp();
                break;
            case Key.Down:
                scroller.LineDown();
                break;
            case Key.PageUp:
                scroller.PageUp();
                break;
            case Key.PageDown:
                scroller.PageDown();
                break;
            case Key.Home:
                scroller.ScrollToHome();
                break;
            case Key.End:
                scroller.ScrollToEnd();
                break;
            case Key.Escape:
                Disclosure.SetCurrentValue(Expander.IsExpandedProperty, false);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
