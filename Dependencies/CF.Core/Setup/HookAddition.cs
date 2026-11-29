namespace CF.Core.Setup;

/// <summary>The hook, its original lines, and the insertion that Doctor showed.</summary>
public sealed record HookAddition
{
    /// <summary>
    /// Creates the addition.
    /// </summary>
    /// <param name="kind">Which hook it is.</param>
    /// <param name="shownPath">The path of the hook as it is shown to the person.</param>
    /// <param name="before">The original lines of the hook.</param>
    /// <param name="after">The lines with the insertion.</param>
    public HookAddition(HookKind kind, string shownPath, DoctorExcerpt before, DoctorExcerpt after)
    {
        Kind = kind;
        ShownPath = shownPath;
        Before = before;
        After = after;
    }

    /// <summary>Which hook it is.</summary>
    public HookKind Kind { get; }

    /// <summary>The path of the hook as it is shown to the person.</summary>
    public string ShownPath { get; }

    /// <summary>The original lines of the hook.</summary>
    public DoctorExcerpt Before { get; }

    /// <summary>The lines with the insertion.</summary>
    public DoctorExcerpt After { get; }
}