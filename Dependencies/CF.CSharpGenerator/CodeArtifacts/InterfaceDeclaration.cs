namespace CF.CodeGeneration;

/// <summary>
/// An interface to write: its name, type parameters, base interfaces and summary.
/// </summary>
public sealed class InterfaceDeclaration : PolymorphicDeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Interface.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Interface;
        }
    }

    /// <summary>
    /// The access modifier of the interface: always Public, and it cannot be set. It hides the one of the base class.
    /// </summary>
    public new AccessModifiers AccessModifier { get; private set; } = AccessModifiers.Public;
}