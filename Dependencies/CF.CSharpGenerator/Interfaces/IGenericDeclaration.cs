namespace CF.CodeGeneration;

/// <summary>
/// A declaration that can have type parameters.
/// </summary>
public interface IGenericDeclaration
{
    /// <summary>
    /// True when GenericParams has at least one type parameter.
    /// </summary>
    bool IsGeneric { get; }

    /// <summary>
    /// The type parameters of the declaration with their constraints; null or empty when it is not generic.
    /// </summary>
    GenericParameterList GenericParams { get; set; }
}