using CF.Core.Code;

namespace CF.Analysis.Style;

/// <summary>
/// One place in a file that does not follow a style check.
/// </summary>
internal sealed class StyleMatch
{
    public StyleMatch(SourceSpan location, SourceSpan reach)
    {
        Location = location;
        Reach = reach;
    }

    /// <summary>The code the finding marks, as the SDK marks it.</summary>
    public SourceSpan Location { get; }

    /// <summary>The code a change has to touch for the finding to be about that change.</summary>
    public SourceSpan Reach { get; }
}