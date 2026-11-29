using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// The panel of a comparison token and its keys: Up and Down move the highlight (in the field of a number they change the
/// number, in a value list they move between the rows), Enter chooses or keeps the field or adds the next row, Delete takes
/// away an empty row, Esc closes with no change.
/// </summary>
internal sealed partial class ComparisonPanel : UserControl
{
    private readonly PickerHighlight _highlight;
    private ComparisonPickerViewModel _watched;

    public ComparisonPanel()
    {
        InitializeComponent();
        _highlight = new PickerHighlight(this);
        Surface.AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
        AttachedToVisualTree += OnAttached;
        DataContextChanged += OnModelChanged;
    }

    private ComparisonPickerViewModel Model
    {
        get
        {
            return DataContext as ComparisonPickerViewModel;
        }
    }

    /// <summary>
    /// Puts the keyboard on the text box of a value row of the list.
    /// </summary>
    /// <param name="row">The row whose text box takes the keyboard.</param>
    public void FocusRow(ValueRowViewModel row)
    {
        var box = BoxOf(row);

        if(box == null)
            return;

        box.Focus();
        box.SelectAll();
    }

    private void OnAttached(object sender, VisualTreeAttachmentEventArgs e)
    {
        Dispatcher.UIThread.Post(TakeKeyboard, DispatcherPriority.Loaded);
    }

    private void OnModelChanged(object sender, EventArgs e)
    {
        Watch();
    }

    private void Watch()
    {
        if(_watched != null)
        {
            _watched.ValueFocusRequested -= OnValueFocusRequested;
            _watched.RowFocusRequested -= OnRowFocusRequested;
        }

        _watched = Model;

        if(_watched != null)
        {
            _watched.ValueFocusRequested += OnValueFocusRequested;
            _watched.RowFocusRequested += OnRowFocusRequested;
        }
    }

    private void OnValueFocusRequested()
    {
        Dispatcher.UIThread.Post(TakeKeyboard, DispatcherPriority.Loaded);
    }

    private void OnRowFocusRequested(ValueRowViewModel row)
    {
        var focus = new ValueRowFocus(this, row);

        focus.Post();
    }

    private TextBox BoxOf(ValueRowViewModel row)
    {
        foreach(var candidate in this.GetVisualDescendants().OfType<TextBox>())
        {
            if(candidate.DataContext == row)
                return candidate;
        }

        return null;
    }

    private void TakeKeyboard()
    {
        var model = Model;

        if(model != null && model.ShowsField)
        {
            Field.Focus();
            Field.SelectAll();
            return;
        }

        if(model != null && model.ShowsRange)
        {
            HighBox.Focus();
            HighBox.SelectAll();
            return;
        }

        if(model != null && model.ShowsList && model.Rows.Count > 0)
        {
            FocusRow(model.Rows[0]);
        }
        else
        {
            Surface.Focus();
        }
    }

    private ValueRowViewModel FocusedRow()
    {
        var topLevel = TopLevel.GetTopLevel(this);

        if(topLevel == null || topLevel.FocusManager == null)
            return null;

        var box = topLevel.FocusManager.GetFocusedElement() as TextBox;

        if(box == null)
            return null;

        return box.DataContext as ValueRowViewModel;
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

        if(!Handle(e.Key))
            return;

        e.Handled = true;
    }

    private bool Handle(Key key)
    {
        switch(key)
        {
            case Key.Up:
                StepOrMove(-1);
                return true;
            case Key.Down:
                StepOrMove(1);
                return true;
            case Key.Enter:
                KeepOrChoose();
                return true;
            case Key.Delete:
                return RemoveFocusedEmptyRow();
            case Key.Escape:
                Escape();
                return true;
            default:
                return false;
        }
    }

    private bool RemoveFocusedEmptyRow()
    {
        var row = FocusedRow();
        var model = Model;

        if(row == null || model == null)
            return false;

        return model.RemoveEmptyRow(row);
    }

    private void Escape()
    {
        if(Model != null)
            Model.Escape();

        PopupKeyboard.GiveBack(this);
    }

    private void StepOrMove(int step)
    {
        var row = FocusedRow();
        var model = Model;

        if(row != null)
        {
            MoveRow(model, row, step);
        }
        else if(model != null && model.ShowsRange && (LowBox.IsKeyboardFocusWithin || HighBox.IsKeyboardFocusWithin))
        {
            model.StepRange(HighBox.IsKeyboardFocusWithin, -step);
        }
        else if(model != null && model.ShowsField && Field.IsKeyboardFocusWithin)
        {
            model.Step(-step);
        }
        else
        {
            MoveHighlightInView(step);
        }
    }

    private static void MoveRow(ComparisonPickerViewModel model, ValueRowViewModel row, int step)
    {
        if(model != null)
            model.MoveRow(row, step);
    }

    private void MoveHighlightInView(int step)
    {
        if(Model != null)
            Model.MoveHighlight(step);

        _highlight.Reveal();
    }

    private void KeepOrChoose()
    {
        if(Model == null)
            return;

        var row = FocusedRow();

        if(row != null)
        {
            Model.EnterInRow(row);
        }
        else if(Model.ShowsRange && LowBox.IsKeyboardFocusWithin)
        {
            HighBox.Focus();
        }
        else if(Model.ShowsRange && HighBox.IsKeyboardFocusWithin)
        {
            Model.CommitRange();
        }
        else if(Model.ShowsField && Field.IsKeyboardFocusWithin)
        {
            Model.CommitField();
        }
        else
        {
            Model.ChooseHighlighted();
        }

        if(!Model.IsOpen)
            PopupKeyboard.GiveBack(this);
    }
}