using Avalonia.Media;

namespace CF.App.Dashboard;

/// <summary>The fill and the contrasting sign of one chart mark.</summary>
internal sealed record ReviewMarkInk
{
    public ReviewMarkInk(IBrush fill, IBrush sign)
    {
        Fill = fill;
        Sign = sign;
    }

    public IBrush Fill { get; }

    public IBrush Sign { get; }
}