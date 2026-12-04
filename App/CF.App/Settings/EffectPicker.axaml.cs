using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CF.Core.Findings;

namespace CF.App.Settings;

/// <summary>Opens a choice of effects and returns focus to the box after committing or cancelling.</summary>
internal sealed partial class EffectPicker : UserControl
{
    private static double PickerGap { get; } = 6;

    public EffectPicker()
    {
        InitializeComponent();
        Picker.CustomPopupPlacementCallback = PlacePicker;
        Picker.Child.AddHandler(KeyDownEvent, OnPickerKey, RoutingStrategies.Tunnel);
    }

    private static void PlacePicker(CustomPopupPlacement placement)
    {
        var topLevel = TopLevel.GetTopLevel(placement.Target);
        var height = topLevel != null ? topLevel.Bounds.Height : double.PositiveInfinity;
        var below = height - placement.AnchorRectangle.Bottom - PickerGap >= placement.PopupSize.Height;

        placement.Anchor = below ? PopupAnchor.BottomRight : PopupAnchor.TopRight;
        placement.Gravity = below ? PopupGravity.BottomLeft : PopupGravity.TopLeft;
        placement.Offset = new Point(0, below ? PickerGap : -PickerGap);
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX | PopupPositionerConstraintAdjustment.SlideY
            | PopupPositionerConstraintAdjustment.ResizeX | PopupPositionerConstraintAdjustment.ResizeY;
    }

    private void OpenPicker(object sender, RoutedEventArgs e)
    {
        var editor = DataContext as EffectEditorViewModel;

        if(editor == null)
            return;

        PickerOptions.ItemsSource = new List<EffectPickerOption>
        {
            new EffectPickerOption(Severity.Block, "Listed under Blocks on Rules.", editor.Cell.Kind),
            new EffectPickerOption(Severity.Warn, "Listed under Warns on Rules.", editor.Cell.Kind),
            new EffectPickerOption(null, "Listed under Off on Rules.", editor.Cell.Kind)
        };
        Picker.IsOpen = true;
    }

    private void PickerOpened(object sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(FocusCurrentOption, DispatcherPriority.Loaded);
    }

    private void FocusCurrentOption()
    {
        if(!Picker.IsOpen)
            return;

        foreach(var button in Buttons())
        {
            if(button.DataContext is EffectPickerOption option && option.IsCurrent)
            {
                button.Focus(NavigationMethod.Directional);
                return;
            }
        }
    }

    private void ChooseEffect(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;

        if(button == null)
            return;

        var option = button.DataContext as EffectPickerOption;
        var editor = DataContext as EffectEditorViewModel;

        if(option == null || editor == null)
            return;

        ClosePicker();
        editor.Choose(option.Effect);
    }

    private void OnPickerKey(object sender, KeyEventArgs e)
    {
        if(e.Key == Key.Escape)
        {
            ClosePicker();
            e.Handled = true;
        }
        else if(e.Key == Key.Up || e.Key == Key.Down)
        {
            var buttons = Buttons();
            var focused = FindFocusedIndex(buttons);

            if(buttons.Count > 0)
                buttons[Math.Clamp(focused + (e.Key == Key.Up ? -1 : 1), 0, buttons.Count - 1)].Focus(NavigationMethod.Directional);

            e.Handled = true;
        }
    }

    private static int FindFocusedIndex(List<Button> buttons)
    {
        for(var i = 0; i < buttons.Count; i++)
        {
            if(buttons[i].IsKeyboardFocusWithin)
                return i;
        }

        return -1;
    }

    private List<Button> Buttons()
    {
        var buttons = new List<Button>();

        foreach(var visual in PickerOptions.GetVisualDescendants())
        {
            if(visual is Button button)
                buttons.Add(button);
        }

        return buttons;
    }

    private void ClosePicker()
    {
        Picker.IsOpen = false;
        Trigger.Focus(NavigationMethod.Tab);
    }
}