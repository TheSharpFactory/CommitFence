namespace CF.CodeGeneration;

/// <summary>
/// A using directive of the generated file: a namespace, with an alias when one is required.
/// </summary>
public sealed class UsingNamespace
{
    /// <summary>
    /// The namespace that is used.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The alias of the namespace; it is written only when AliasRequired is true.
    /// </summary>
    public string Alias { get; set; }

    /// <summary>
    /// The comment written on the same line, right after the semicolon of an alias.
    /// </summary>
    public string AliasComment { get; set; }

    /// <summary>
    /// True when the directive is written as an alias ('using Alias = Name;').
    /// </summary>
    public bool AliasRequired { get; set; }
}