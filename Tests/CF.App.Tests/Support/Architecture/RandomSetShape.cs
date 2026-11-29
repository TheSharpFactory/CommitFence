namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// The shape of the random module sets a test of the diagram draws: how many modules, how dense their directions, how many sets
/// and how wide the canvas.
/// </summary>
internal sealed class RandomSetShape
{
    public int Count { get; init; }

    public double Density { get; init; }

    public int Sets { get; init; }

    public double Viewport { get; init; }
}