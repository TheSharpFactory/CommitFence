using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// What is decided for one place: the steps to take, or the reason there is no fix.
/// </summary>
internal sealed class FixDecision
{
    private FixDecision(IReadOnlyList<FixStep> steps, string reason)
    {
        Steps = steps;
        Reason = reason;
    }

    /// <summary>True when there are steps to take; false when there is a reason.</summary>
    public bool IsFix
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>The steps to take, in order; empty when there is a reason.</summary>
    public IReadOnlyList<FixStep> Steps { get; }

    /// <summary>Why there is no fix, in plain words; nothing when there is one.</summary>
    public string Reason { get; }

    /// <summary>The steps that fix the place.</summary>
    public static FixDecision Fix(IReadOnlyList<FixStep> steps)
    {
        return new FixDecision(steps, null);
    }

    /// <summary>No fix, for this reason.</summary>
    public static FixDecision NoFix(string reason)
    {
        return new FixDecision(new List<FixStep>(), reason);
    }
}