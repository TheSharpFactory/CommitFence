using Avalonia.Media;

namespace CF.App.Dashboard;

/// <summary>
/// What drawing one chart label needs: its text, position, theme token, alignment, and weight.
/// </summary>
internal sealed class ChartTextRequest
{
    public string Text { get; init; }

    public double X { get; init; }

    public double Baseline { get; init; }

    public string Token { get; init; }

    public TextAlignment Alignment { get; init; }

    public FontWeight Weight { get; init; } = FontWeight.Normal;
}