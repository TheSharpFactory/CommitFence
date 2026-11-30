using System.Collections.Generic;
using CF.Core.Findings;
using CF.Languages.CSharp.Meaning;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// What became of building one unit.
/// </summary>
/// <remarks>
/// It says whether the unit succeeded (the only thing a dependent may rely on), what it found, how it is covered, and
/// the facts of the meaning analyzer when its log was closed correctly.
/// </remarks>
internal sealed class UnitOutcome
{
    private UnitOutcome()
    {
    }

    public bool Succeeded { get; init; }

    public CoverageStatus Status { get; init; }

    public string Reason { get; init; }

    public IReadOnlyList<Finding> Findings { get; init; }

    public UnitFacts Facts { get; init; }

    /// <summary>
    /// The errors that made the build fail, counted in words, or null when the build did not fail.
    /// </summary>
    public string BuildErrors { get; init; }

    /// <summary>
    /// The same outcome with more findings, which come first.
    /// </summary>
    public UnitOutcome WithMoreFindings(IReadOnlyList<Finding> more)
    {
        var combined = new List<Finding>(more.Count + Findings.Count);

        combined.AddRange(more);
        combined.AddRange(Findings);
        return new UnitOutcome
        {
            Succeeded = Succeeded,
            Status = Status,
            Reason = Reason,
            Findings = combined,
            Facts = Facts,
            BuildErrors = BuildErrors
        };
    }

    /// <summary>
    /// The same outcome with a reason: how it is covered, in words, although it succeeded.
    /// </summary>
    public UnitOutcome WithReason(string reason)
    {
        return new UnitOutcome
        {
            Succeeded = Succeeded,
            Status = Status,
            Reason = reason,
            Findings = Findings,
            Facts = Facts,
            BuildErrors = BuildErrors
        };
    }

    public static UnitOutcome Fine(IReadOnlyList<Finding> findings, UnitFacts facts)
    {
        return new UnitOutcome
        {
            Succeeded = true,
            Status = CoverageStatus.Reviewed,
            Reason = string.Empty,
            Findings = findings,
            Facts = facts
        };
    }

    public static UnitOutcome Broken(string errors, IReadOnlyList<Finding> findings)
    {
        return new UnitOutcome
        {
            Succeeded = false,
            Status = CoverageStatus.Reviewed,
            Reason = "the build fails: " + errors,
            Findings = findings,
            BuildErrors = errors
        };
    }

    public static UnitOutcome NoEvidence(string reason)
    {
        return NoEvidence(reason, new List<Finding>());
    }

    public static UnitOutcome NoEvidence(string reason, IReadOnlyList<Finding> findings)
    {
        return new UnitOutcome
        {
            Succeeded = false,
            Status = CoverageStatus.Failed,
            Reason = reason,
            Findings = findings
        };
    }
}