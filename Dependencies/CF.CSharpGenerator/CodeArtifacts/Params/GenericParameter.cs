namespace CF.CodeGeneration;

/// <summary>
/// A type parameter of a generic type or method, with its constraint.
/// </summary>
public sealed class GenericParameter
{
    /// <summary>
    /// The name of the type parameter ('T').
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// What follows the colon of the where clause ('class', 'new()'); null or blank for none.
    /// </summary>
    public string Constraint { get; set; }

    /// <summary>
    /// The name of the type parameter.
    /// </summary>
    /// <returns>The Name.</returns>
    public override string ToString()
    {
        return Name;
    }
}