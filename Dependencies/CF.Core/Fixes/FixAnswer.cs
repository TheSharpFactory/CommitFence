namespace CF.Core.Fixes;

/// <summary>The fix, or the reason it could not be prepared. An empty answer means the rule has no fix.</summary>
public sealed record FixAnswer
{
    /// <summary>Creates the answer.</summary>
    /// <param name="fix">The fix, or null when there is none.</param>
    /// <param name="reason">Why no fix could be prepared, or null when the rule has no fix or the fix is given.</param>
    public FixAnswer(Fix fix = null, string reason = null)
    {
        Fix = fix;
        Reason = reason;
    }

    /// <summary>The fix, or null when there is none.</summary>
    public Fix Fix { get; }

    /// <summary>Why no fix could be prepared, or null.</summary>
    public string Reason { get; }

    /// <summary>The message to show when there is no fix.</summary>
    public string NoFixText
    {
        get { return Reason == null ? "No automatic fix." : "No automatic fix: " + Reason; }
    }
}