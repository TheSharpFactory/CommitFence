using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CF.App.Rules.Page;

/// <summary>
/// The panel of a picker. Its code is the keys: typing narrows the list, Up, Down, Home and End
/// move the highlight, Enter chooses, Esc closes with no change, and the keyboard goes back to the token.
/// </summary>
internal sealed partial class PickerPanel : UserControl
{
    private readonly PickerHighlight _highlight;

    public PickerPanel()
    {
        InitializeComponent();
        _highlight = new PickerHighlight(this);
        Surface.AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AttachedToVisualTree += OnAttached;
    }

    private PickerViewModel Model
    {
        get
        {
            return DataContext as PickerViewModel;
        }
    }

    private void OnAttached(object sender, VisualTreeAttachmentEventArgs e)
    {
        Dispatcher.UIThread.Post(TakeKeyboard, DispatcherPriority.Loaded);
    }

    private void TakeKeyboard()
    {
        var model = Model;

        if(model != null && model.HasFindRow)
        {
            Find.Focus();
        }
        else
        {
            Surface.Focus();
        }
    }

    private void OnKeyDownTunnel(object sender, KeyEventArgs e)
    {
        if(Model == null)
            return;

        if(e.Key == Key.Tab)
        {
            Model.Close();
            return;
        }

        if(!Handle(Model, e.Key))
            return;

        e.Handled = true;
    }

    private bool Handle(PickerViewModel model, Key key)
    {
        switch(key)
        {
            case Key.Up:
                model.MoveHighlight(-1);
                _highlight.Reveal();
                return true;
            case Key.Down:
                model.MoveHighlight(1);
                _highlight.Reveal();
                return true;
            case Key.Home when model.FindText.Length == 0:
                model.MoveHighlight(int.MinValue);
                _highlight.Reveal();
                return true;
            case Key.End when model.FindText.Length == 0:
                model.MoveHighlight(int.MaxValue);
                _highlight.Reveal();
                return true;
            case Key.Enter:
                model.ChooseHighlighted();
                PopupKeyboard.GiveBack(this);
                return true;
            case Key.Escape:
                model.Escape();
                PopupKeyboard.GiveBack(this);
                return true;
            default:
                return false;
        }
    }
}