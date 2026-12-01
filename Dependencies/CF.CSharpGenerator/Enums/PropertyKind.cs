namespace CF.CodeGeneration;

/// <summary>
/// The ways a property can be written.
/// </summary>
public enum PropertyKind
{
    /// <summary>
    /// A property with a backing field, a getter and a setter.
    /// </summary>
    Full,

    /// <summary>
    /// A property with a backing field and a getter only.
    /// </summary>
    FullNoSetter,

    /// <summary>
    /// An automatic property with a getter and a setter.
    /// </summary>
    Auto,

    /// <summary>
    /// An automatic property with a getter only.
    /// </summary>
    AutoNoSetter
}