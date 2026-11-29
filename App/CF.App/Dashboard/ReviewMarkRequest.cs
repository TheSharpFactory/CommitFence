using Avalonia;
using Avalonia.Media;
using CF.Core.Review;

namespace CF.App.Dashboard;

/// <summary>
/// What drawing the mark of a review's outcome needs: where it is drawn, in which box, the outcome, its ink, and whether it is
/// the mark of the key.
/// </summary>
internal sealed class ReviewMarkRequest
{
    public DrawingContext Context { get; init; }

    public Rect Box { get; init; }

    public ReviewOutcome Kind { get; init; }

    public ReviewMarkInk Ink { get; init; }

    public bool Key { get; init; }
}