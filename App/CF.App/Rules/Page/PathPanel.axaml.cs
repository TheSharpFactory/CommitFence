using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// The panel of a path token and its keys: Enter keeps the pattern and closes (an empty field removes the path), Esc and Tab
/// close with no change.
/// </summary>
internal sealed partial class PathPanel : UserControl
{
    public PathPanel()
    {
        InitializeComponent();
        Surface.AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AttachedToVisualTree += OnAttached;
    }

    private PathPieceViewModel Model
    {
        get
        {
            return DataContext as PathPieceViewModel;
        }
    }

    private void OnAttached(object sender, VisualTreeAttachmentEventArgs e)
    {
        Dispatcher.UIThread.Post(TakeKeyboard, DispatcherPriority.Loaded);
    }

    private void TakeKeyboard()
    {
        var text = Field.Text;

        Field.Focus();
        Field.CaretIndex = text == null ? 0 : text.Length;
    }

    private void OnKeyDownTunnel(object sender, KeyEventArgs e)
    {
        if(Model == null)
            return;

        switch(e.Key)
        {
            case Key.Tab:
                Model.Cancel();
                return;
            case Key.Enter:
                if(Model.Commit())
                    PopupKeyboard.GiveBack(this);

                e.Handled = true;
                return;
            case Key.Escape:
                Model.Cancel();
                PopupKeyboard.GiveBack(this);
                e.Handled = true;
                return;
        }
    }
}