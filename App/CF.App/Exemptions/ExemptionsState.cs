namespace CF.App.Exemptions;

/// <summary>
/// What the screen is saying about the last commit.
/// </summary>
internal enum ExemptionsState
{
    /// <summary>The first scan is reading.</summary>
    Scanning,

    /// <summary>Exemptions were found.</summary>
    Listed,

    /// <summary>The commit holds no exemption.</summary>
    NoExemption,

    /// <summary>The repository has no commit yet.</summary>
    NoCommit,

    /// <summary>The commit could not be read.</summary>
    Failed
}