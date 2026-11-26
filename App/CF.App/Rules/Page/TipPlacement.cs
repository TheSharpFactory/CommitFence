using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.VisualTree;

namespace CF.App.Rules.Page;

/// <summary>
/// Puts a tooltip outside the whole condition or path token, allowing for the room above it in the sheet.
/// </summary>
internal static class TipPlacement
{
    private const double _gap = 8;

    public static readonly AttachedProperty<bool> AvoidsHeadProperty = AvaloniaProperty.RegisterAttached<Control, bool>("AvoidsHead", typeof(TipPlacement));

    static TipPlacement()
    {
        AvoidsHeadProperty.Changed.AddClassHandler<Control>((token, args) =>
        {
            if(args.NewValue is true)
            {
                ToolTip.SetCustomPopupPlacementCallback(token, Place);
                ToolTip.SetPlacement(token, PlacementMode.Custom);
            }
            else
            {
                token.ClearValue(ToolTip.PlacementProperty);
                token.ClearValue(ToolTip.CustomPopupPlacementCallbackProperty);
            }
        });
    }

    public static bool GetAvoidsHead(Control token)
    {
        return token.GetValue(AvoidsHeadProperty);
    }

    public static void SetAvoidsHead(Control token, bool value)
    {
        token.SetValue(AvoidsHeadProperty, value);
    }

    private static void Place(CustomPopupPlacement placement)
    {
        var token = placement.Target;
        var piece = token.FindAncestorOfType<ConditionPiece>() ?? token;
        var window = TopLevel.GetTopLevel(token);
        Visual? viewport = token.FindAncestorOfType<ScrollViewer>();
        viewport ??= window;
        // Avalonia supplies the token's anchor in window coordinates. Keep its horizontal position.
        var anchor = placement.AnchorRectangle;
        if(window != null && piece.TranslatePoint(default, window) is { } origin)
            placement.AnchorRectangle = new Rect(anchor.X, origin.Y, anchor.Width, piece.Bounds.Height);

        var height = placement.PopupSize.Height;
        var bounds = placement.AnchorRectangle;
        var top = viewport == null ? bounds.Y : piece.TranslatePoint(default, viewport)?.Y ?? bounds.Y;
        var roomAbove = top - _gap;
        var roomBelow = (window?.Bounds.Height ?? double.PositiveInfinity) - bounds.Bottom - _gap;
        var below = roomAbove < height && (roomBelow >= height || roomBelow >= bounds.Y - _gap);
        var wanted = below ? bounds.Bottom + _gap : bounds.Y - height - _gap;
        var fitted = Math.Clamp(wanted, 0, Math.Max(0, (window?.Bounds.Height ?? double.PositiveInfinity) - height));

        placement.Anchor = below ? PopupAnchor.Bottom : PopupAnchor.Top;
        placement.Gravity = below ? PopupGravity.Bottom : PopupGravity.Top;
        placement.Offset = new Point(0, (below ? _gap : -_gap) + fitted - wanted);
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.SlideX;
    }
}
