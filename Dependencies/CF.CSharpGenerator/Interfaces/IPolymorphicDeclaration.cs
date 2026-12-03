#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// A declaration that can name interfaces in its base list.
/// </summary>
public interface IPolymorphicDeclaration : IComplexDeclaration
{
    /// <summary>
    /// True when Interfaces has at least one interface.
    /// </summary>
    bool ImplementsInterfaces { get; }

    /// <summary>
    /// The interfaces the declaration implements or extends, as written in the base list; null or empty for none.
    /// </summary>
    List<string> Interfaces { get; set; }
}