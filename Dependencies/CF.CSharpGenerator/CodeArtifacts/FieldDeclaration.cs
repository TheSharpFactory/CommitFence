namespace CF.CodeGeneration;

/// <summary>
/// A field to write: its modifiers, type, name, initial value and summary.
/// </summary>
public sealed class FieldDeclaration : ComplexDeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Field.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Field;
        }
    }

    /// <summary>
    /// Makes a field declaration whose access modifier is Private.
    /// </summary>
    public FieldDeclaration()
    {
        AccessModifier = AccessModifiers.Private;
    }

    /// <summary>
    /// The access modifier of the setter. A field has no setter, so it is not written. Default is None.
    /// </summary>
    public AccessModifiers SetterModifier { get; set; } = AccessModifiers.None;

    /// <summary>
    /// The initial value of the field as C#; null or blank writes none.
    /// </summary>
    public string DefaultValue { get; set; }

    /// <summary>
    /// True when the field is written with the readonly modifier. Default is false.
    /// </summary>
    public bool IsReadonly { get; set; }
}