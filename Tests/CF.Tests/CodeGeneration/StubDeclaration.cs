using System.Collections.Generic;
using CF.CodeGeneration;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// A declaration of any kind the generator has no class for (a struct), so that the header writer can be driven with it.
/// </summary>
public sealed class StubDeclaration : IDeclaration
{
    /// <summary>
    /// Makes a declaration of the given kind.
    /// </summary>
    /// <param name="artifact">The kind of the declaration.</param>
    public StubDeclaration(ArtifactKind artifact)
    {
        Artifact = artifact;
    }

    /// <summary>
    /// The kind of the declaration.
    /// </summary>
    public ArtifactKind Artifact { get; }

    /// <summary>
    /// The access modifier.
    /// </summary>
    public AccessModifiers AccessModifier { get; set; }

    /// <summary>
    /// The name.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The summary lines.
    /// </summary>
    public List<string> Summary { get; set; }

    /// <summary>
    /// Whether the declaration is partial.
    /// </summary>
    public bool IsPartial { get; set; }

    /// <summary>
    /// The namespace.
    /// </summary>
    public string Namespace { get; set; }
}