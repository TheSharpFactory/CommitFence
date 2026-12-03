#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// The declarations that can be generic and can name interfaces: classes, interfaces and methods.
/// </summary>
public abstract class PolymorphicDeclarationBase : ComplexDeclarationBase, IGenericDeclaration, IPolymorphicDeclaration
{
    /// <summary>
    /// The interfaces the declaration implements or extends, as written in the base list; null or empty for none.
    /// </summary>
    public List<string> Interfaces { get; set; }

    /// <summary>
    /// True when GenericParams has at least one type parameter; false when it is null or empty.
    /// </summary>
    public bool IsGeneric { get { return GenericParams != null && GenericParams.Count > 0; } }

    /// <summary>
    /// True when Interfaces has at least one interface; false when it is null or empty.
    /// </summary>
    public bool ImplementsInterfaces { get { return Interfaces != null && Interfaces.Count > 0; } }

    /// <summary>
    /// The type parameters of the declaration with their constraints; null or empty when it is not generic.
    /// </summary>
    public GenericParameterList GenericParams { get; set; }
}