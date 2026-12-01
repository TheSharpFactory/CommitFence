using System.Collections.Generic;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The lines the model writes for one element of a documentation comment that is about one name: a type parameter or a parameter.
/// </summary>
internal sealed class CommentPart
{
    public CommentPart(string name, IReadOnlyList<string> lines)
    {
        Name = name;
        Lines = lines;
    }

    /// <summary>The name the element is about, as the reader of the code compares it: without the at sign.</summary>
    public string Name { get; }

    /// <summary>The lines of the element, each without indentation and line ending.</summary>
    public IReadOnlyList<string> Lines { get; }
}