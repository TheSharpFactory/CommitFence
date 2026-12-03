namespace CF.CodeGeneration;

/// <summary>
/// An enum to write: its access modifier, name, underlying type and summary.
/// </summary>
public sealed class EnumDeclaration : DeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Enum.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Enum;
        }
    }

    /// <summary>
    /// The underlying type of the enum ('byte', 'long'); null writes none, so the enum is an int.
    /// </summary>
    public TypeInfo BaseType { get; set; }
}