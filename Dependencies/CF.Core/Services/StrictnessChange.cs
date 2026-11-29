using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>The mappings and file revisions before and after a strictness change.</summary>
public sealed record StrictnessChange
{
    /// <summary>Creates a strictness change.</summary>
    /// <param name="before">The strictness before the change.</param>
    /// <param name="after">The strictness after the change.</param>
    /// <param name="previousRevision">The revision of the file before the change.</param>
    /// <param name="revision">The revision of the file after the change.</param>
    public StrictnessChange(Strictness before, Strictness after, string previousRevision, string revision)
    {
        Before = before;
        After = after;
        PreviousRevision = previousRevision;
        Revision = revision;
    }

    /// <summary>The strictness before the change.</summary>
    public Strictness Before { get; init; }

    /// <summary>The strictness after the change.</summary>
    public Strictness After { get; init; }

    /// <summary>The revision of the file before the change.</summary>
    public string PreviousRevision { get; init; }

    /// <summary>The revision of the file after the change.</summary>
    public string Revision { get; init; }
}