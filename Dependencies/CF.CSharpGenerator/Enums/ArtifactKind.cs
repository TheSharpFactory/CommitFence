namespace CF.CodeGeneration;

/// <summary>
/// The kinds of declaration that can be written.
/// </summary>
public enum ArtifactKind
{
    /// <summary>
    /// A class.
    /// </summary>
    Class,

    /// <summary>
    /// An interface.
    /// </summary>
    Interface,

    /// <summary>
    /// An enum.
    /// </summary>
    Enum,

    /// <summary>
    /// A member of an enum.
    /// </summary>
    EnumMember,

    /// <summary>
    /// A struct.
    /// </summary>
    Struct,

    /// <summary>
    /// A property.
    /// </summary>
    Property,

    /// <summary>
    /// A field.
    /// </summary>
    Field,

    /// <summary>
    /// A method.
    /// </summary>
    Method,

    /// <summary>
    /// A constructor.
    /// </summary>
    Constructor
}