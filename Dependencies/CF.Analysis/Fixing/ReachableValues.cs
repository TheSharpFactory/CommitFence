using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What a writer can reach at a place: its values in its own order, or the reason it reaches none.
/// </summary>
internal sealed class ReachableValues
{
    private ReachableValues(IReadOnlyList<ReachableValue> values, string reason)
    {
        Values = values;
        Reason = reason;
    }

    /// <summary>The values the writer reaches, in its own order; empty when it reaches none.</summary>
    public IReadOnlyList<ReachableValue> Values { get; }

    /// <summary>The writer's own reason for reaching none, in plain words; nothing when it gives none.</summary>
    public string Reason { get; }

    /// <summary>The values a writer reaches, in its own order.</summary>
    public static ReachableValues Of(IReadOnlyList<ReachableValue> values)
    {
        return new ReachableValues(values, null);
    }

    /// <summary>A writer that reaches nothing at the place, with its reason in plain words.</summary>
    public static ReachableValues Refused(string reason)
    {
        return new ReachableValues(new List<ReachableValue>(), reason);
    }
}