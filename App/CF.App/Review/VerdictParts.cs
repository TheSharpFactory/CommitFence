using System.Collections.Generic;

namespace CF.App.Review;

/// <summary>
/// What a verdict is made of: its kind, its heading, its lead, its counts and its facts.
/// </summary>
internal sealed class VerdictParts
{
    public VerdictKind Kind { get; init; }

    public string Heading { get; init; }

    public string Lead { get; init; }

    public IReadOnlyList<CountPieceViewModel> Counts { get; init; }

    public IReadOnlyList<FactViewModel> Facts { get; init; }
}