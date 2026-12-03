namespace CF.CodeGeneration;

/// <summary>
/// The head of an auto property as C# text: everything up to and including its accessors. Every part is written as
/// given; the modifiers may be null or empty.
/// </summary>
public sealed class PropertyHead
{
    /// <summary>
    /// The text before the type ("public", "internal static"); null or empty for none.
    /// </summary>
    public string Modifiers { get; set; }

    /// <summary>
    /// The type of the property.
    /// </summary>
    public string Type { get; set; }

    /// <summary>
    /// The name of the property.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The accessors written between the braces ("get;", "get; init;", "get; private set;").
    /// </summary>
    public string Accessors { get; set; }
}