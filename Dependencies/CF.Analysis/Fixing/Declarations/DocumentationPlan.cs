using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What a writer of documentation does at one place: the changes to the text with the lines of comment they add and the
/// sentence that says so; or that there is nothing to do; or the reason the place is left alone.
/// </summary>
internal sealed class DocumentationPlan
{
    private DocumentationPlan()
    {
    }

    /// <summary>Why the place is left alone, in plain words; nothing when it is not.</summary>
    public string Reason { get; private init; }

    /// <summary>True when the declaration has what the writer is there to give it.</summary>
    public bool IsNothing { get; private init; }

    /// <summary>The changes to the text.</summary>
    public IReadOnlyList<TextEdit> Edits { get; private init; } = new List<TextEdit>();

    /// <summary>The lines of comment the changes add, each without its indentation and its line ending.</summary>
    public IReadOnlyList<string> Lines { get; private init; } = new List<string>();

    /// <summary>The sentence that says what is written.</summary>
    public string Sentence { get; private init; }

    /// <summary>The place is left alone, for this reason.</summary>
    /// <param name="reason">The reason, in plain words.</param>
    public static DocumentationPlan Refused(string reason)
    {
        return new DocumentationPlan { Reason = reason };
    }

    /// <summary>There is nothing to write: the declaration has what the writer gives.</summary>
    public static DocumentationPlan Nothing()
    {
        return new DocumentationPlan { IsNothing = true };
    }

    /// <summary>Lines of comment are written.</summary>
    /// <param name="edits">The changes to the text.</param>
    /// <param name="lines">The lines of comment they add.</param>
    /// <param name="sentence">The sentence that says what is written.</param>
    public static DocumentationPlan Written(IReadOnlyList<TextEdit> edits, IReadOnlyList<string> lines, string sentence)
    {
        return new DocumentationPlan { Edits = edits, Lines = lines, Sentence = sentence };
    }
}