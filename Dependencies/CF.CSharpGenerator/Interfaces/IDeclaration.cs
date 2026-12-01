#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// What every declaration has: its kind, access modifier, name, summary, whether it is partial, and the namespace it is
/// written in.
/// </summary>
public interface IDeclaration
{
    /// <summary>
    /// The kind of declaration this is.
    /// </summary>
    ArtifactKind Artifact { get; }

    /// <summary>
    /// The access modifier written before the declaration; None writes nothing.
    /// </summary>
    AccessModifiers AccessModifier { get; set; }

    /// <summary>
    /// The name of the declared type or member.
    /// </summary>
    string Name { get; set; }

    /// <summary>
    /// The lines of the summary of the documentation comment, one paragraph for each; null or empty writes no comment.
    /// </summary>
    List<string> Summary { get; set; }

    /// <summary>
    /// True when the declaration is partial.
    /// </summary>
    bool IsPartial { get; set; }

    /// <summary>
    /// The namespace the declaration is written in.
    /// </summary>
    string Namespace { get; set; }
}