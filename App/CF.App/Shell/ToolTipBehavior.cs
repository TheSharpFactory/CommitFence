using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CF.App.Shell;

/// <summary>Gives every tooltip the same timing and edge clearance, including tooltips reached by keyboard.</summary>
internal sealed class ToolTipBehavior : AvaloniaObject
{
    public static readonly AttachedProperty<bool> RowFocusProperty = AvaloniaProperty.RegisterAttached<ToolTipBehavior, Control, bool>("RowFocus");
    public static readonly AttachedProperty<bool> ToRightProperty = AvaloniaProperty.RegisterAttached<ToolTipBehavior, Control, bool>("ToRight");

    private static readonly ConditionalWeakTable<TopLevel, TipState> _windows = new ConditionalWeakTable<TopLevel, TipState>();

    static ToolTipBehavior()
    {
        ToolTip.TipProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            if(ToolTip.GetTip(control) == null)
                return;

            if(ToolTip.GetPlacement(control) == PlacementMode.Custom)
                return;

            ToolTip.SetCustomPopupPlacementCallback(control, Place);
            ToolTip.SetPlacement(control, PlacementMode.Custom);
        });
        ToolTip.IsOpenProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if(change.NewValue is true && TopLevel.GetTopLevel(control) is { } window)
                _windows.GetOrCreateValue(window).Open = control;
        });
        InputElement.GotFocusEvent.AddClassHandler<Control>((control, args) =>
        {
            if(ReferenceEquals(control, args.Source) && args.NavigationMethod != NavigationMethod.Pointer)
                StartFocus(control);
        });
        InputElement.LostFocusEvent.AddClassHandler<Control>((control, args) =>
        {
            if(ReferenceEquals(control, args.Source))
                EndFocus(control);
        });
        RowFocusProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if(change.NewValue is true)
                StartFocus(control);
            else
                EndFocus(control);
        });
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((window, args) =>
        {
            if(args.Key == Key.Escape && _windows.TryGetValue(window, out var state))
                args.Handled = state.Dismiss();
        }, RoutingStrategies.Tunnel);
    }

    public static void Initialize()
    {
        // Register the app-wide defaults before any controls are shown.
    }

    public static bool GetRowFocus(Control control) { return control.GetValue(RowFocusProperty); }
    public static void SetRowFocus(Control control, bool value) { control.SetValue(RowFocusProperty, value); }
    public static bool GetToRight(Control control) { return control.GetValue(ToRightProperty); }
    public static void SetToRight(Control control, bool value) { control.SetValue(ToRightProperty, value); }

    private static void StartFocus(Control control)
    {
        if(ToolTip.GetTip(control) != null && TopLevel.GetTopLevel(control) is { } window)
            _windows.GetOrCreateValue(window).Focus(control);
    }

    private static void EndFocus(Control control)
    {
        if(TopLevel.GetTopLevel(control) is { } window && _windows.TryGetValue(window, out var state))
            state.Blur(control);
    }

    private static void Place(CustomPopupPlacement placement)
    {
        if(placement.Target is not Control target)
            return;

        var window = TopLevel.GetTopLevel(target);
        var bounds = placement.AnchorRectangle;
        var size = placement.PopupSize;
        var gap = GetRowFocus(target) || target.IsKeyboardFocusWithin ? 12 : 8;
        if(window == null)
            return;

        var limit = window.ClientSize;
        var right = GetToRight(target);
        if(right && bounds.Right + gap + size.Width <= limit.Width - 8)
        {
            placement.Anchor = PopupAnchor.Right;
            placement.Gravity = PopupGravity.Right;
            placement.Offset = new Point(gap, Fit(bounds.Center.Y - size.Height / 2, size.Height, limit.Height));
        }
        else if(right && bounds.X - gap - size.Width >= 8)
        {
            placement.Anchor = PopupAnchor.Left;
            placement.Gravity = PopupGravity.Left;
            placement.Offset = new Point(-gap, Fit(bounds.Center.Y - size.Height / 2, size.Height, limit.Height));
        }
        else
        {
            var below = bounds.Bottom + gap + size.Height <= limit.Height - 8 || bounds.Y < limit.Height - bounds.Bottom;
            placement.Anchor = below ? PopupAnchor.BottomLeft : PopupAnchor.TopLeft;
            placement.Gravity = below ? PopupGravity.BottomRight : PopupGravity.TopRight;
            placement.Offset = new Point(Fit(bounds.X, size.Width, limit.Width), below ? gap : -gap);
        }

        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX | PopupPositionerConstraintAdjustment.SlideY;
    }

    private static double Fit(double start, double length, double limit)
    {
        return Math.Clamp(start, 8, Math.Max(8, limit - length - 8)) - start;
    }

    private sealed class TipState
    {
        private IDisposable? _wait;
        private Control? _focused;

        public Control? Open { get; set; }

        public void Focus(Control control)
        {
            _wait?.Dispose();
            _focused = control;
            _wait = DispatcherTimer.RunOnce(() =>
            {
                if(control.IsEffectivelyVisible && (control.IsFocused || GetRowFocus(control)))
                    ToolTip.SetIsOpen(control, true);
            }, TimeSpan.FromMilliseconds(ToolTip.GetShowDelay(control)));
        }

        public void Blur(Control control)
        {
            if(ReferenceEquals(control, _focused))
            {
                _wait?.Dispose();
                _focused = null;
                ToolTip.SetIsOpen(control, false);
            }
        }

        public bool Dismiss()
        {
            _wait?.Dispose();
            _focused = null;
            if(Open == null || !ToolTip.GetIsOpen(Open))
                return false;

            ToolTip.SetIsOpen(Open, false);
            Open = null;
            return true;
        }
    }
}
