#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// What every declaration has: its kind, access modifier, name, summary, whether it is partial, and the namespace it is
/// written in.
/// </summary>
public abstract class DeclarationBase : IDeclaration
{
    /// <summary>
    /// The kind of declaration this is: a class, an interface, an enum, a member of one of them, a method and so on.
    /// </summary>
    public abstract ArtifactKind Artifact { get; }

    /// <summary>
    /// The access modifier written before the declaration; None writes nothing. Default is Private for fields and
    /// Public for all other artifacts.
    /// </summary>
    public AccessModifiers AccessModifier { get; set; } = AccessModifiers.Public;

    /// <summary>
    /// The name of the declared type or member.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The lines of the summary of the documentation comment, one paragraph for each; null or empty writes no comment.
    /// </summary>
    public List<string> Summary { get; set; }

    /// <summary>
    /// True when the declaration is partial (a partial type, or a partial method without a body). Default is false.
    /// </summary>
    public bool IsPartial { get; set; }

    /// <summary>
    /// The namespace the declaration is written in; the methods that write a namespace and the header of a partial type
    /// read it.
    /// </summary>
    public string Namespace { get; set; }
}