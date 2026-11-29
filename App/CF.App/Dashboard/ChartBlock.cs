using CF.Core.Review;

namespace CF.App.Dashboard;

/// <summary>A block of one kind in a day's column, as high as it is drawn.</summary>
internal readonly record struct ChartBlock
{
    public ChartBlock(ReviewOutcome kind, double height)
    {
        Kind = kind;
        Height = height;
    }

    public ReviewOutcome Kind { get; }

    public double Height { get; }
}