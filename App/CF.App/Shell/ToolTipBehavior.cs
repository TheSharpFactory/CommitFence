using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CF.App.Rules;

namespace CF.App.Shell;

/// <summary>Gives every tooltip the same timing and edge clearance, including tooltips reached by keyboard.</summary>
internal sealed class ToolTipBehavior : AvaloniaObject
{
    public static readonly AttachedProperty<bool> RowFocusProperty = AvaloniaProperty.RegisterAttached<ToolTipBehavior, Control, bool>("RowFocus");
    public static readonly AttachedProperty<bool> LineLinkProperty = AvaloniaProperty.RegisterAttached<ToolTipBehavior, Control, bool>("LineLink");
    public static readonly AttachedProperty<Control> LineWordsProperty = AvaloniaProperty.RegisterAttached<ToolTipBehavior, Control, Control>("LineWords");

    private static readonly ConditionalWeakTable<TopLevel, TipState> _windows = new ConditionalWeakTable<TopLevel, TipState>();

    static ToolTipBehavior()
    {
        LineLinkProperty.Changed.AddClassHandler<Control>(OnLineLinkChanged);
        ToolTip.TipProperty.Changed.AddClassHandler<Control>(OnTipChanged);
        ToolTip.IsOpenProperty.Changed.AddClassHandler<Control>(OnIsOpenChanged);
        InputElement.GotFocusEvent.AddClassHandler<Control>(OnGotFocus);
        InputElement.LostFocusEvent.AddClassHandler<Control>(OnLostFocus);
        RowFocusProperty.Changed.AddClassHandler<Control>(OnRowFocusChanged);
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>(OnWindowKeyDown, RoutingStrategies.Tunnel);
    }

    public static void Initialize()
    {
        // Register the app-wide defaults before any controls are shown.
    }

    public static bool GetRowFocus(Control control)
    {
        return control.GetValue(RowFocusProperty);
    }

    public static void SetRowFocus(Control control, bool value)
    {
        control.SetValue(RowFocusProperty, value);
    }

    public static bool GetLineLink(Control control)
    {
        return control.GetValue(LineLinkProperty);
    }

    public static void SetLineLink(Control control, bool value)
    {
        control.SetValue(LineLinkProperty, value);
    }

    public static Control GetLineWords(Control control)
    {
        return control.GetValue(LineWordsProperty);
    }

    public static void SetLineWords(Control control, Control value)
    {
        control.SetValue(LineWordsProperty, value);
    }

    private static void OnLineLinkChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        if(change.NewValue is bool enabled && enabled)
        {
            ToolTip.AddToolTipOpeningHandler(control, FitLineTip);
        }
        else
        {
            ToolTip.RemoveToolTipOpeningHandler(control, FitLineTip);
        }
    }

    private static void OnTipChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        if(ToolTip.GetTip(control) == null)
            return;

        if(ToolTip.GetPlacement(control) == PlacementMode.Custom)
            return;

        ToolTip.SetCustomPopupPlacementCallback(control, Place);
        ToolTip.SetPlacement(control, PlacementMode.Custom);
    }

    private static void OnIsOpenChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        if(change.NewValue is bool isOpen && isOpen)
        {
            var window = TopLevel.GetTopLevel(control);

            if(window != null)
                _windows.GetOrCreateValue(window).Open = control;
        }
    }

    private static void OnGotFocus(Control control, FocusChangedEventArgs args)
    {
        if(ReferenceEquals(control, args.Source) && args.NavigationMethod != NavigationMethod.Pointer)
            StartFocus(control);
    }

    private static void OnLostFocus(Control control, RoutedEventArgs args)
    {
        if(ReferenceEquals(control, args.Source))
            EndFocus(control);
    }

    private static void OnRowFocusChanged(Control control, AvaloniaPropertyChangedEventArgs change)
    {
        if(change.NewValue is bool focused && focused)
        {
            StartFocus(control);
        }
        else
        {
            EndFocus(control);
        }
    }

    private static void OnWindowKeyDown(TopLevel window, KeyEventArgs args)
    {
        if(args.Key == Key.Escape && _windows.TryGetValue(window, out var state))
            args.Handled = state.Dismiss();
    }

    private static void StartFocus(Control control)
    {
        if(ToolTip.GetTip(control) == null)
            return;

        var window = TopLevel.GetTopLevel(control);

        if(window != null)
            _windows.GetOrCreateValue(window).Focus(control);
    }

    private static void EndFocus(Control control)
    {
        var window = TopLevel.GetTopLevel(control);

        if(window != null && _windows.TryGetValue(window, out var state))
            state.Blur(control);
    }

    private static void Place(CustomPopupPlacement placement)
    {
        var target = placement.Target as Control;

        if(target == null)
            return;

        var window = TopLevel.GetTopLevel(target);
        var bounds = placement.AnchorRectangle;
        var size = placement.PopupSize;
        var gap = GetRowFocus(target) || target.IsKeyboardFocusWithin ? 12 : 8;

        if(window == null)
            return;

        var limit = window.ClientSize;

        if(GetLineLink(target))
        {
            var area = LineTipArea(target, gap);

            placement.Anchor = PopupAnchor.TopLeft;
            placement.Gravity = PopupGravity.BottomLeft;
            placement.Offset = new Point(area.Right, Math.Clamp(0, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
            placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.None;
            return;
        }

        var below = bounds.Bottom + gap + size.Height <= limit.Height - 8 || bounds.Y < limit.Height - bounds.Bottom;

        placement.Anchor = below ? PopupAnchor.BottomLeft : PopupAnchor.TopLeft;
        placement.Gravity = below ? PopupGravity.BottomRight : PopupGravity.TopRight;
        placement.Offset = new Point(Fit(bounds.X, size.Width, limit.Width), below ? gap : -gap);
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX | PopupPositionerConstraintAdjustment.SlideY;
    }

    private static void FitLineTip(object sender, CancelRoutedEventArgs args)
    {
        var target = sender as Control;

        if(target == null)
            return;

        var tip = ToolTip.GetTip(target) as ToolTip;

        if(tip == null)
            return;

        var gap = GetRowFocus(target) || target.IsKeyboardFocusWithin ? 12 : 8;
        var area = LineTipArea(target, gap);

        if(area.Width < 1 || area.Height < 1)
        {
            args.Cancel = true;
            return;
        }

        var room = LineTipRoom(target, -area.Right);

        tip.MaxWidth = Math.Min(area.Width, room >= 160 ? Math.Min(room, 280) : 280);
        tip.MaxHeight = area.Height;
    }

    private static Rect LineTipArea(Control target, double gap)
    {
        var viewport = target.FindAncestorOfType<ScrollContentPresenter>();

        if(viewport == null)
            return default;

        var origin = target.TranslatePoint(default, viewport);

        if(!origin.HasValue)
            return default;

        var originPoint = origin.Value;

        // Keep the entire link column clear, including links wider than the one being hovered.
        var row = target.FindAncestorOfType<Grid>();
        var linkColumn = row.ColumnDefinitions[Grid.GetColumn(target)].ActualWidth;
        var columnLeft = originPoint.X + target.Bounds.Width + target.Margin.Right - linkColumn;
        var right = Math.Min(originPoint.X - gap, columnLeft);
        var rules = target.FindAncestorOfType<RulesView>();
        var bounds = rules.LineTipVerticalBounds(viewport, originPoint.Y, viewport.Bounds.Height);

        return new Rect(8 - originPoint.X, bounds.Top - originPoint.Y, Math.Max(0, right - 8), Math.Max(0, bounds.Bottom - bounds.Top));
    }

    private static double LineTipRoom(Control target, double gap)
    {
        if(GetLineWords(target) is Grid words)
        {
            var right = MaxVisibleRight(words, target);

            return -right - gap - 8;
        }

        var row = target.FindAncestorOfType<Grid>();

        if(row == null)
            return 0;

        var title = FindTitleBlock(row);
        var rightOfTitle = TranslatedX(title, title.TextLayout.Width, target);

        return -rightOfTitle - gap - 8;
    }

    private static double MaxVisibleRight(Grid words, Control target)
    {
        var found = false;
        var right = double.NegativeInfinity;

        foreach(var child in words.Children)
        {
            if(!child.IsVisible)
                continue;

            var edge = TranslatedX(child, child.Bounds.Width, target);

            if(!found || edge > right)
            {
                right = edge;
                found = true;
            }
        }

        if(!found)
            throw new InvalidOperationException("No visible words were found in the line tooltip row.");

        return right;
    }

    private static TextBlock FindTitleBlock(Grid row)
    {
        foreach(var child in row.Children)
        {
            if(child is TextBlock text && Grid.GetColumn(text) == 1)
                return text;
        }

        throw new InvalidOperationException("No title text block was found in column 1 of the row.");
    }

    private static double TranslatedX(Control child, double x, Control target)
    {
        var point = child.TranslatePoint(new Point(x, 0), target);

        if(!point.HasValue)
            return 0;

        return point.Value.X;
    }

    private static double Fit(double start, double length, double limit)
    {
        return Math.Clamp(start, 8, Math.Max(8, limit - length - 8)) - start;
    }
}