namespace CF.CodeGeneration;

/// <summary>
/// A property to write: its kind, modifiers, type, name, default value and summary.
/// </summary>
public sealed class PropertyDeclaration : ComplexDeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Property.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Property;
        }
    }

    /// <summary>
    /// The way the property is written: automatic or with a backing field, with or without a setter. Default is Auto.
    /// </summary>
    public PropertyKind Kind { get; set; } = PropertyKind.Auto;

    /// <summary>
    /// The access modifier written before the setter; None writes none. Default is None.
    /// </summary>
    public AccessModifiers SetterModifier { get; set; } = AccessModifiers.None;

    /// <summary>
    /// The initial value of the property as C#; null or blank writes none.
    /// </summary>
    public string DefaultValue { get; set; }

    /// <summary>
    /// The name of the field behind a Full property; null or blank makes it from the name of the property (Name becomes
    /// _name).
    /// </summary>
    public string BackingField { get; set; }
}