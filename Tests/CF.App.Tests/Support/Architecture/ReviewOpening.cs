using CF.Core.Ports;

namespace CF.App.Tests.Support.Architecture;

/// <summary>
/// The review the Architecture screen may link to: the judgment the test says a held review has, and the one the screen asked to
/// open.
/// </summary>
internal sealed class ReviewOpening
{
    /// <summary>
    /// The judgment of the review the test holds; null when it holds none.
    /// </summary>
    public StructureJudgment Held { get; set; }

    /// <summary>
    /// The judgment the screen last asked to open; null until it asks.
    /// </summary>
    public StructureJudgment Requested { get; private set; }

    public bool Holds(StructureJudgment judgment)
    {
        return judgment == Held;
    }

    public void Open(StructureJudgment judgment)
    {
        Requested = judgment;
    }
}