namespace CF.CodeGeneration;

/// <summary>
/// A declaration that has a type and modifiers of inheritance: a class, an interface, a field, a property, a method or
/// a constructor.
/// </summary>
public interface IComplexDeclaration : IDeclaration
{
    /// <summary>
    /// The inheritance modifier written after the access modifier; None writes none.
    /// </summary>
    InheritanceModifiers InheritanceModifier { get; set; }

    /// <summary>
    /// True when the declaration is static.
    /// </summary>
    bool IsStatic { get; set; }

    /// <summary>
    /// True when the member is declared inside an interface: it is written without modifiers.
    /// </summary>
    bool IsInterfaceMember { get; set; }

    /// <summary>
    /// The type of a field or a property, or the return type of a method.
    /// </summary>
    TypeInfo ReturnType { get; set; }

    /// <summary>
    /// The words that describe the type in the documentation comment; null or blank describes the type itself instead.
    /// </summary>
    string ReturnTypeForComments { get; set; }
}