namespace CF.Core.Fixes;

/// <summary>The fix, or the reason it could not be prepared. An empty answer means nothing is known about a fix.</summary>
public sealed record FixAnswer
{
    /// <summary>Creates the answer.</summary>
    /// <param name="fix">The fix, or null when there is none.</param>
    /// <param name="reason">The sentence that says why no fix could be prepared, or null when none is known or the fix is given.</param>
    public FixAnswer(Fix fix = null, string reason = null)
    {
        Fix = fix;
        Reason = reason;
    }

    /// <summary>The fix, or null when there is none.</summary>
    public Fix Fix { get; }

    /// <summary>The sentence that says why no fix could be prepared, as a person reads it, or null.</summary>
    public string Reason { get; }

    /// <summary>Whether the settings could not be read.</summary>
    public bool SettingsProblem { get; init; }

    /// <summary>The message to show when there is no fix.</summary>
    public string NoFixText
    {
        get { return Reason == null ? "No automatic fix." : Reason; }
    }
}