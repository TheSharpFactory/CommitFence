using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// Puts a tooltip outside the whole condition or path token, allowing for the room above it in the sheet.
/// </summary>
internal static class TipPlacement
{
    private static double Gap { get; } = 8;

    private static readonly FuncValueConverter<Size, double> _maxTipWidth = new FuncValueConverter<Size, double>(MaxTipWidthOf);
    private static readonly FuncValueConverter<Size, double> _maxTipHeight = new FuncValueConverter<Size, double>(MaxTipHeightOf);

    public static readonly AttachedProperty<bool> AvoidsHeadProperty = AvaloniaProperty.RegisterAttached<Control, bool>("AvoidsHead", typeof(TipPlacement));

    static TipPlacement()
    {
        AvoidsHeadProperty.Changed.AddClassHandler<Control>(OnAvoidsHeadChanged);
    }

    public static bool GetAvoidsHead(Control token)
    {
        return token.GetValue(AvoidsHeadProperty);
    }

    public static void SetAvoidsHead(Control token, bool value)
    {
        token.SetValue(AvoidsHeadProperty, value);
    }

    private static void OnAvoidsHeadChanged(Control token, AvaloniaPropertyChangedEventArgs args)
    {
        if(args.NewValue is bool avoids && avoids)
        {
            ToolTip.AddToolTipOpeningHandler(token, FitTip);
            ToolTip.SetCustomPopupPlacementCallback(token, Place);
            ToolTip.SetPlacement(token, PlacementMode.Custom);
        }
        else
        {
            ToolTip.RemoveToolTipOpeningHandler(token, FitTip);
            token.ClearValue(ToolTip.PlacementProperty);
            token.ClearValue(ToolTip.CustomPopupPlacementCallbackProperty);
        }
    }

    private static double MaxTipWidthOf(Size size)
    {
        return Math.Min(360, WithMargins(size.Width));
    }

    private static double MaxTipHeightOf(Size size)
    {
        return WithMargins(size.Height);
    }

    private static void FitTip(object sender, CancelRoutedEventArgs args)
    {
        var token = sender as Control;

        if(token == null)
            return;

        var window = TopLevel.GetTopLevel(token);

        if(window == null)
            return;

        if(ToolTip.GetTip(token) is string text)
        {
            var tip = new ToolTip
            {
                Content = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }
                }
            };

            tip.Bind(Layoutable.MaxWidthProperty, new Binding(nameof(TopLevel.ClientSize)) { Source = window, Converter = _maxTipWidth });
            tip.Bind(Layoutable.MaxHeightProperty, new Binding(nameof(TopLevel.ClientSize)) { Source = window, Converter = _maxTipHeight });
            ToolTip.SetTip(token, tip);
        }
        else if(ToolTip.GetTip(token) is ToolTip tip)
        {
            tip.SetCurrentValue(Layoutable.MaxWidthProperty, Math.Min(360, WithMargins(window.ClientSize.Width)));
            tip.SetCurrentValue(Layoutable.MaxHeightProperty, WithMargins(window.ClientSize.Height));
        }
    }

    private static void Place(CustomPopupPlacement placement)
    {
        var token = placement.Target;
        var piece = PieceOf(token);
        var window = TopLevel.GetTopLevel(token);
        var viewport = ViewportOf(token, window);

        if(window != null)
            UsePieceHeight(placement, piece, window);

        var size = placement.PopupSize;
        var width = window == null ? double.PositiveInfinity : window.ClientSize.Width;
        var height = window == null ? double.PositiveInfinity : window.ClientSize.Height;
        var bounds = placement.AnchorRectangle;
        var top = TopIn(piece, viewport, bounds.Y);
        var roomAbove = top - Gap;
        var roomBelow = height - bounds.Bottom - Gap;
        var below = roomAbove < size.Height && (roomBelow >= size.Height || roomBelow >= bounds.Y - Gap);
        var wantedX = bounds.Center.X - (size.Width / 2);
        var wantedY = below ? bounds.Bottom + Gap : bounds.Y - size.Height - Gap;

        placement.Anchor = below ? PopupAnchor.Bottom : PopupAnchor.Top;
        placement.Gravity = below ? PopupGravity.Bottom : PopupGravity.Top;
        placement.Offset = new Point(FitOffset(wantedX, size.Width, width), (below ? Gap : -Gap) + FitOffset(wantedY, size.Height, height));
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX;
    }

    private static Visual PieceOf(Visual token)
    {
        var condition = token.FindAncestorOfType<ConditionPiece>();

        if(condition == null)
            return token;

        return condition;
    }

    private static Visual ViewportOf(Visual token, TopLevel window)
    {
        var scroller = token.FindAncestorOfType<ScrollViewer>();

        if(scroller == null)
            return window;

        return scroller;
    }

    private static void UsePieceHeight(CustomPopupPlacement placement, Visual piece, TopLevel window)
    {
        // Avalonia supplies the token's anchor in window coordinates. Use the whole piece's height.
        var anchor = placement.AnchorRectangle;
        var origin = piece.TranslatePoint(default, window);

        if(origin.HasValue)
            placement.AnchorRectangle = new Rect(anchor.X, origin.Value.Y, anchor.Width, piece.Bounds.Height);
    }

    private static double TopIn(Visual piece, Visual viewport, double fallback)
    {
        if(viewport == null)
            return fallback;

        var translated = piece.TranslatePoint(default, viewport);

        if(translated.HasValue)
            return translated.Value.Y;

        return fallback;
    }

    private static double WithMargins(double length)
    {
        return Math.Max(0, length - (2 * Gap));
    }

    private static double FitOffset(double start, double length, double available)
    {
        var lastStart = Math.Max(0, available - length);
        var margin = Math.Min(Gap, lastStart / 2);

        return Math.Clamp(start, margin, lastStart - margin) - start;
    }
}