namespace CF.Core.Fixes;

/// <summary>The result of applying the preview. A reason is supplied when the write was refused or failed.</summary>
public sealed record FixApplied
{
    /// <summary>
    /// Creates the result.
    /// </summary>
    /// <param name="reason">Why the write was refused or failed; nothing when the preview was applied.</param>
    public FixApplied(string reason = null)
    {
        Reason = reason;
    }

    /// <summary>Why the write was refused or failed; nothing when the preview was applied.</summary>
    public string Reason { get; }

    /// <summary>Whether the working file no longer matches the preview.</summary>
    public bool FileChanged { get; init; }

    /// <summary>Whether the preview was applied.</summary>
    public bool Succeeded
    {
        get { return Reason == null; }
    }
}