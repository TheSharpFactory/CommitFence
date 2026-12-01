#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// The declarations that have a type, inheritance and attributes: classes, interfaces, fields, properties, methods and
/// constructors.
/// </summary>
public abstract class ComplexDeclarationBase : DeclarationBase, IComplexDeclaration
{
    /// <summary>
    /// The inheritance modifier written after the access modifier (abstract, sealed, virtual, override or new); None
    /// writes none.
    /// </summary>
    public InheritanceModifiers InheritanceModifier { get; set; } = InheritanceModifiers.None;

    /// <summary>
    /// True when the declaration is static. Default is false.
    /// </summary>
    public bool IsStatic { get; set; }

    /// <summary>
    /// True when the member is declared inside an interface: it is written without access and inheritance modifiers.
    /// Default is false.
    /// </summary>
    public bool IsInterfaceMember { get; set; }

    /// <summary>
    /// The type of a field or a property, or the return type of a method. Default is void.
    /// </summary>
    public TypeInfo ReturnType { get; set; } = TypeInfo.Void;

    /// <summary>
    /// The words that describe the type in the documentation comment; null or blank describes the type itself instead.
    /// </summary>
    public string ReturnTypeForComments { get; set; }

    /// <summary>
    /// The attributes written above the declaration, one line each and without the brackets; null or empty for none.
    /// </summary>
    public List<string> Attributes { get; set; }
}