using System;
using System.Collections.Generic;

namespace CF.Core.Setup;

/// <summary>
/// The readiness verdict, its evidence, and when the diagnosis ran. A record, so that a copy can show the same diagnosis
/// with other results.
/// </summary>
public sealed record DoctorReport
{
    /// <summary>Results in display order; empty when nothing ran, never null.</summary>
    public IReadOnlyList<DoctorCheckResult> Checks { get; init; }

    /// <summary>Facts about the current machine.</summary>
    public DoctorMachineFacts Machine { get; init; }

    /// <summary>When the diagnosis finished.</summary>
    public DateTimeOffset CheckedAt { get; init; }

    /// <summary>Time from start to finish.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>The verdict heading.</summary>
    public string Heading { get; init; }

    /// <summary>What the results mean for a push.</summary>
    public DoctorText Verdict { get; init; }

    /// <summary>Whether all checks passed.</summary>
    public bool Ready
    {
        get
        {
            foreach(var check in Checks)
            {
                if(check.Outcome != DoctorOutcome.Passes)
                    return false;
            }

            return true;
        }
    }
}