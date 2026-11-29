using Avalonia.Data.Converters;

namespace CF.App.Rules;

/// <summary>
/// Where the menu of an effect stands against its row, so that its right edge is in line with the effect control's:
/// the control's right edge is 62 from the row's content edge, and 28 more in one pane, where the row ends with an arrow.
/// </summary>
internal static class MenuOffset
{
    private static double TwoPanes { get; } = -62;
    private static double OnePane { get; } = -90;

    public static readonly FuncValueConverter<bool, double> Horizontal = new FuncValueConverter<bool, double>(HorizontalOffset);

    private static double HorizontalOffset(bool isOnePane)
    {
        if(isOnePane)
            return OnePane;

        return TwoPanes;
    }
}