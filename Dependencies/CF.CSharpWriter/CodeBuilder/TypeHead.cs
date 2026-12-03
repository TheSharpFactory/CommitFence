namespace CF.CodeGeneration;

/// <summary>
/// The head of a type declaration as C# text: everything before its body. Every part is written as given; the
/// modifiers, the base list and the constraints may be null or empty.
/// </summary>
internal sealed class TypeHead
{
    /// <summary>
    /// The text before the keyword ("public sealed partial"); null or empty for none.
    /// </summary>
    public string Modifiers { get; set; }

    /// <summary>
    /// The keyword of the kind of type ("class", "record struct").
    /// </summary>
    public string Keyword { get; set; }

    /// <summary>
    /// The name of the type: everything between the keyword and the base list, so it carries the type parameters and
    /// a primary constructor.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// What follows the ':' ("Base(name), IDisposable"); null or empty for none.
    /// </summary>
    public string BaseList { get; set; }

    /// <summary>
    /// The where clauses ("where T : class"); null or empty for none.
    /// </summary>
    public string Constraints { get; set; }
}