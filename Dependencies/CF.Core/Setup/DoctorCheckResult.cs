namespace CF.Core.Setup;

/// <summary>
/// The result of running one Doctor check. A record, because a check copies a result with its title or the path of the
/// hook it found changed.
/// </summary>
public sealed record DoctorCheckResult
{
    /// <summary>
    /// Creates the result of the check with one title under one heading.
    /// </summary>
    /// <param name="group">The heading above this check.</param>
    /// <param name="title">The check's title.</param>
    public DoctorCheckResult(string group, string title)
    {
        Group = group;
        Title = title;
    }

    /// <summary>The heading above this check.</summary>
    public string Group { get; init; }

    /// <summary>The check's title.</summary>
    public string Title { get; init; }

    /// <summary>Whether the check ran and passed.</summary>
    public DoctorOutcome Outcome { get; init; }

    /// <summary>What the check found. Always set: every result says what it found.</summary>
    public DoctorText Found { get; init; }

    /// <summary>Advice and actions for a failing check; null when there are none.</summary>
    public DoctorFix Fix { get; init; }

    /// <summary>The consequence used to choose the verdict when the check fails.</summary>
    public DoctorImpact Impact { get; init; } = DoctorImpact.Review;

    /// <summary>An SDK version found for the machine panel, if any.</summary>
    public string SdkVersion { get; init; }

    /// <summary>The full path of the pre-push script the check found, if any.</summary>
    public string HookPath { get; init; }
}