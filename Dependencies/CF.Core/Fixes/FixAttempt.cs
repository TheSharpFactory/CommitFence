namespace CF.Core.Fixes;

/// <summary>Whether a fixer ran, and the reason if the run failed.</summary>
public sealed record FixAttempt
{
    /// <summary>
    /// Creates the attempt.
    /// </summary>
    /// <param name="ran">Whether the fixer ran.</param>
    /// <param name="reason">Why the run failed; nothing when it did not fail.</param>
    public FixAttempt(bool ran, string reason = null)
    {
        Ran = ran;
        Reason = reason;
    }

    /// <summary>Whether the fixer ran.</summary>
    public bool Ran { get; }

    /// <summary>Why the run failed; nothing when it did not fail.</summary>
    public string Reason { get; }
}