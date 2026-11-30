namespace CF.Core.Code;

/// <summary>
/// Where the value of a property comes from.
/// </summary>
public enum PropertyKind
{
    /// <summary>
    /// Known from reading the file alone.
    /// </summary>
    Syntax,

    /// <summary>
    /// Known only from the compiler, not from reading the file alone.
    /// </summary>
    Meaning
}