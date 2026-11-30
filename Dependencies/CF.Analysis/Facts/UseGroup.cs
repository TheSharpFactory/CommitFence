using System.Collections.Generic;

namespace CF.Analysis.Facts;

/// <summary>
/// One target that a member uses, with every place it is used, as plain values.
/// </summary>
internal sealed class UseGroup
{
    public UseGroup(UseTarget target, IReadOnlyList<UseSpot> spots)
    {
        Target = target;
        Spots = spots;
    }

    /// <summary>What is used: the member or type, the type that holds it and where that lives.</summary>
    public UseTarget Target { get; }

    /// <summary>The places, in file order.</summary>
    public IReadOnlyList<UseSpot> Spots { get; }
}