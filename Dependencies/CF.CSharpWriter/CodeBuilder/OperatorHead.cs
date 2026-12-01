namespace CF.CodeGeneration;

/// <summary>
/// The head of an operator or a conversion operator as C# text: everything before the body. Every part is written
/// as given; the modifiers may be null or empty.
/// </summary>
public sealed class OperatorHead
{
    /// <summary>
    /// The text before the return type ("public static"); null or empty for none.
    /// </summary>
    public string Modifiers { get; set; }

    /// <summary>
    /// What is written before the word operator: the return type of an operator ("Money"), or "implicit" or
    /// "explicit" for a conversion.
    /// </summary>
    public string Before { get; set; }

    /// <summary>
    /// What is written after the word operator: the symbol of an operator ("+"), or the target type of a conversion
    /// ("decimal").
    /// </summary>
    public string Operator { get; set; }

    /// <summary>
    /// The text between the parentheses ("Money left, Money right").
    /// </summary>
    public string Parameters { get; set; }
}