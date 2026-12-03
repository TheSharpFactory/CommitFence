using System.Collections.Generic;

namespace CF.Core.Fixes;

/// <summary>
/// What comes back from a fix: the text, the places fixed, the places left as they were, and what the person must know.
/// </summary>
public sealed class FixedCode
{
    /// <summary>
    /// The fixed text; the same text when nothing was fixed.
    /// </summary>
    public string Text { get; init; }

    /// <summary>
    /// The line of each place fixed, counted from 1 in the original text.
    /// </summary>
    public IReadOnlyList<int> Fixed { get; init; }

    /// <summary>
    /// Each place that was not fixed, with its reason.
    /// </summary>
    public IReadOnlyList<PlaceNotFixed> NotFixed { get; init; }

    /// <summary>
    /// One sentence for each place whose fix changes what the program does, or leaves words for the person to write;
    /// empty when no fix does.
    /// </summary>
    public IReadOnlyList<string> Changes { get; init; }
}