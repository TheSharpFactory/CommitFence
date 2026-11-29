namespace CF.Core.Ports;

/// <summary>How a push review ended, as kept in the history format.</summary>
public enum RecordedReviewOutcome
{
    /// <summary>The review found nothing.</summary>
    Clean,

    /// <summary>The review found warnings.</summary>
    Warned,

    /// <summary>The review refused the push.</summary>
    Blocked,

    /// <summary>The review could not finish.</summary>
    Incomplete
}