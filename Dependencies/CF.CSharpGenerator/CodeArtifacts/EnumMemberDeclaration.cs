namespace CF.CodeGeneration;

/// <summary>
/// A member of an enum to write: its name, its value and its summary.
/// </summary>
public sealed class EnumMemberDeclaration : DeclarationBase
{
    /// <summary>
    /// The kind of declaration, always EnumMember.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.EnumMember;
        }
    }

    /// <summary>
    /// The value of the member as C#; null or blank writes the member without a value.
    /// </summary>
    public string Value { get; set; }
}