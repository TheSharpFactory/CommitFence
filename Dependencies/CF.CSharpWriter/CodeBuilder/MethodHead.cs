namespace CF.CodeGeneration;

/// <summary>
/// The head of a method or a delegate as C# text: everything before the body. Every part is written as given; the
/// modifiers, the parameters and the constraints may be null or empty.
/// </summary>
public sealed class MethodHead
{
    /// <summary>
    /// The text before the return type ("public static"); null or empty for none.
    /// </summary>
    public string Modifiers { get; set; }

    /// <summary>
    /// The return type of the method ("void", "Task&lt;int&gt;").
    /// </summary>
    public string ReturnType { get; set; }

    /// <summary>
    /// The name of the method; it carries the type parameters ("Find&lt;T&gt;").
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The text between the parentheses ("int id, ref string name"); null or empty for none.
    /// </summary>
    public string Parameters { get; set; }

    /// <summary>
    /// The where clauses ("where T : class"); null or empty for none.
    /// </summary>
    public string Constraints { get; set; }
}