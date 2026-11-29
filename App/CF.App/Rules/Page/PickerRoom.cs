using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// Keeps a picker under its token and inside the window. It opens 6 under the token, never above it. A token that is not fully in view
/// is first scrolled to 16 under the head. When the room below is too short,
/// the sheet is scrolled up further, as far as the sheet can go, until the top of the clause that holds the token is 16 under the head (a
/// row is never half-cut). When the sheet has come to its end and the picker still has no room, the sheet gets the missing room as space
/// at its end for as long as the picker is open, and is scrolled again. What still does not fit scrolls inside the picker, which is never
/// taller than the room left below its token, 8 short of the window's bottom edge. Sideways it
/// keeps 8 from the window's edges, moving left. A picker is never wider than the room it has: its least width (340 for most) gives way
/// when the window is narrower. While the picker is open it fits again when the window is resized.
/// </summary>
internal static class PickerRoom
{
    private static double Under { get; } = 6;
    private static double Edge { get; } = 8;
    private static double ClauseFromTop { get; } = 16;

    public static readonly AttachedProperty<bool> FitsProperty = AvaloniaProperty.RegisterAttached<Popup, bool>("Fits", typeof(PickerRoom));

    /// <summary>
    /// The width a picker's surface has at the least when the window has room; it is held back to the room there is.
    /// </summary>
    public static readonly AttachedProperty<double> LeastProperty = AvaloniaProperty.RegisterAttached<Border, double>("Least", typeof(PickerRoom));

    /// <summary>
    /// The margin the content of the sheet had before it was given room at its end.
    /// </summary>
    private static readonly AttachedProperty<Thickness?> _keptMarginProperty = AvaloniaProperty.RegisterAttached<Control, Thickness?>("KeptMargin", typeof(PickerRoom));

    static PickerRoom()
    {
        LeastProperty.Changed.AddClassHandler<Border>(OnLeastChanged);
        FitsProperty.Changed.AddClassHandler<Popup>(OnFitsChanged);
    }

    public static double GetLeast(Border surface)
    {
        return surface.GetValue(LeastProperty);
    }

    public static void SetLeast(Border surface, double value)
    {
        surface.SetValue(LeastProperty, value);
    }

    public static bool GetFits(Popup popup)
    {
        return popup.GetValue(FitsProperty);
    }

    public static void SetFits(Popup popup, bool value)
    {
        popup.SetValue(FitsProperty, value);
    }

    /// <summary>
    /// Fits the picker under its token and inside the window, as the summary of the type says.
    /// </summary>
    /// <param name="popup">The open popup that holds the picker.</param>
    public static void Fit(Popup popup)
    {
        if(!popup.IsOpen)
            return;

        var target = popup.PlacementTarget as Control;
        var child = popup.Child as Control;

        if(target == null || child == null)
            return;

        var window = TopLevel.GetTopLevel(target);

        if(window == null)
            return;

        child.ClearValue(Avalonia.Layout.Layoutable.MaxHeightProperty);
        FitWidth(child, window);
        child.Measure(Size.Infinity);
        KeepFromTheSides(popup, target, child, window);
        var wanted = child.DesiredSize.Height;
        var scroller = target.FindAncestorOfType<ScrollViewer>();

        if(scroller != null)
        {
            ReleaseRoom(scroller);
            ScrollIntoView(scroller, target);
        }

        var room = RoomBelow(target, window);

        if(wanted > room && scroller != null)
        {
            room += ScrollUp(scroller, target);

            if(wanted > room)
            {
                GiveRoom(scroller, wanted - room);
                room += ScrollUp(scroller, target);
            }
        }

        if(wanted > room)
            child.MaxHeight = Math.Max(0, room);

        Nudge(popup);
    }

    /// <summary>
    /// Takes the room a picker was given at the end of the sheet back, when the picker's token stands in a sheet that scrolls.
    /// </summary>
    /// <param name="popup">The popup that closed.</param>
    public static void ReleaseRoomOf(Popup popup)
    {
        var target = popup.PlacementTarget;

        if(target == null)
            return;

        var scroller = target.FindAncestorOfType<ScrollViewer>();

        if(scroller != null)
            ReleaseRoom(scroller);
    }

    private static void OnLeastChanged(Border surface, AvaloniaPropertyChangedEventArgs args)
    {
        surface.MinWidth = (double)args.NewValue;
    }

    private static void OnFitsChanged(Popup popup, AvaloniaPropertyChangedEventArgs args)
    {
        if(args.NewValue is bool fits && fits)
        {
            popup.Opened += OnOpened;
        }
        else
        {
            popup.Opened -= OnOpened;
        }
    }

    private static void OnOpened(object sender, EventArgs e)
    {
        var popup = sender as Popup;

        if(popup == null)
            return;

        var target = popup.PlacementTarget as Control;

        if(target == null)
            return;

        var window = TopLevel.GetTopLevel(target);

        if(window == null)
            return;

        var fit = new PickerFit(popup, window);

        fit.Start();
    }

    private static void FitWidth(Control child, TopLevel window)
    {
        var available = Math.Max(0, window.Bounds.Width - (2 * Edge));

        child.MaxWidth = available;

        foreach(var surface in PickerSurfaces(child))
        {
            surface.MaxWidth = available;
            surface.MinWidth = Math.Min(GetLeast(surface), available);
        }
    }

    private static List<Border> PickerSurfaces(Control child)
    {
        var surfaces = new List<Border>();
        var own = child as Border;

        if(own != null && own.Classes.Contains("picker"))
            surfaces.Add(own);

        foreach(var candidate in child.GetVisualDescendants().OfType<Border>())
        {
            if(candidate.Classes.Contains("picker"))
                surfaces.Add(candidate);
        }

        return surfaces;
    }

    private static Point TranslatedOrZero(Visual from, Point point, Visual to)
    {
        var translated = from.TranslatePoint(point, to);

        if(translated.HasValue)
            return translated.Value;

        return default;
    }

    /// <summary>
    /// The picker's left edge stands in line with its token's; when the picker would come closer than 8 to the window's edge it moves
    /// left (or right) just so far.
    /// </summary>
    private static void KeepFromTheSides(Popup popup, Control target, Control child, TopLevel window)
    {
        var left = TranslatedOrZero(target, default, window).X;
        var wide = child.DesiredSize.Width;
        var offset = 0.0;

        if(left + wide > window.Bounds.Width - Edge)
            offset = window.Bounds.Width - Edge - wide - left;

        popup.HorizontalOffset = Math.Max(offset, Edge - left);
    }

    private static double RoomBelow(Control target, TopLevel window)
    {
        var bottom = TranslatedOrZero(target, new Point(0, target.Bounds.Height), window).Y;

        return window.Bounds.Height - Edge - bottom - Under;
    }

    /// <summary>
    /// A token that is not fully in view is scrolled to 16 under the head, by at most what the sheet can give, before its picker opens.
    /// </summary>
    private static void ScrollIntoView(ScrollViewer scroller, Control target)
    {
        var top = TranslatedOrZero(target, default, scroller).Y;

        if(top >= 0 && top + target.Bounds.Height <= scroller.Viewport.Height)
            return;

        var most = Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height);
        var offset = Math.Clamp(scroller.Offset.Y + top - ClauseFromTop, 0, most);

        scroller.Offset = new Vector(scroller.Offset.X, offset);
        scroller.UpdateLayout();
    }

    /// <summary>
    /// Scrolls the sheet so that the clause of the token stands 16 under the head, by at most what the sheet can give, and answers how
    /// far it went.
    /// </summary>
    private static double ScrollUp(ScrollViewer scroller, Control target)
    {
        var anchor = ClauseOf(target);
        var anchorTop = TranslatedOrZero(anchor, default, scroller).Y;
        var canScroll = Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height - scroller.Offset.Y);
        var by = Math.Clamp(anchorTop - ClauseFromTop, 0, canScroll);

        if(by <= 0)
            return 0;

        scroller.Offset = new Vector(scroller.Offset.X, scroller.Offset.Y + by);
        scroller.UpdateLayout();
        return by;
    }

    private static Control ClauseOf(Control target)
    {
        foreach(var candidate in target.GetVisualAncestors().OfType<Grid>())
        {
            if(candidate.Classes.Contains("clause"))
                return candidate;
        }

        return target;
    }

    /// <summary>
    /// Adds the room a picker still lacks as space at the end of the sheet, so that the sheet can scroll up as far as the picker needs;
    /// the space goes when the picker closes.
    /// </summary>
    private static void GiveRoom(ScrollViewer scroller, double missing)
    {
        var content = scroller.Content as Control;

        if(content == null)
            return;

        var margin = content.Margin;

        content.SetValue(_keptMarginProperty, margin);
        content.Margin = new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom + missing);
        scroller.UpdateLayout();
    }

    private static void ReleaseRoom(ScrollViewer scroller)
    {
        var content = scroller.Content as Control;

        if(content == null)
            return;

        var kept = content.GetValue(_keptMarginProperty);

        if(!kept.HasValue)
            return;

        content.Margin = kept.Value;
        content.ClearValue(_keptMarginProperty);
    }

    /// <summary>
    /// The popup finds its place again from where its token stands now.
    /// </summary>
    private static void Nudge(Popup popup)
    {
        popup.VerticalOffset += 0.01;
        popup.VerticalOffset -= 0.01;
    }
}