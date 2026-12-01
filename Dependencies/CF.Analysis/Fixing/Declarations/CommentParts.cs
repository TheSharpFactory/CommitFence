using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The documentation comment the writers of the model write for a declaration, cut into the pieces a comment is completed by:
/// what stands first, an element for each type parameter, an element for each parameter, and what a returned value is told
/// by. Every line is the model's own, without the indentation and the empty line the model starts with.
/// </summary>
internal sealed class CommentParts
{
    /// <summary>What stands first: the summary, and for a property the value that follows it.</summary>
    public List<string> Top { get; } = new List<string>();

    /// <summary>One element for each type parameter, in the order written.</summary>
    public List<CommentPart> TypeParams { get; } = new List<CommentPart>();

    /// <summary>One element for each parameter, in the order written.</summary>
    public List<CommentPart> Params { get; } = new List<CommentPart>();

    /// <summary>The lines that tell what is returned; none when the declaration returns no value.</summary>
    public List<string> Returns { get; } = new List<string>();

    /// <summary>Every line of the comment, in the order the model writes them: the top, the type parameters, the parameters, the returned value.</summary>
    public List<string> AllLines()
    {
        var lines = new List<string>(Top);

        AddLinesOf(lines, TypeParams);
        AddLinesOf(lines, Params);
        lines.AddRange(Returns);

        return lines;
    }

    private static void AddLinesOf(List<string> lines, List<CommentPart> parts)
    {
        foreach(var part in parts)
        {
            lines.AddRange(part.Lines);
        }
    }
}