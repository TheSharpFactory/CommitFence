#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// The type parameters of a generic type or method, in order.
/// </summary>
public sealed class GenericParameterList : List<GenericParameter>
{
    /// <summary>
    /// Makes an empty list.
    /// </summary>
    public GenericParameterList() : base()
    {
    }

    /// <summary>
    /// Makes an empty list with room for some type parameters.
    /// </summary>
    /// <param name="capacity">The number of type parameters the list can hold before it has to grow.</param>
    public GenericParameterList(int capacity) : base(capacity)
    {
    }

    /// <summary>
    /// Makes a list with a copy of the type parameters of another collection.
    /// </summary>
    /// <param name="collection">The type parameters to copy, in order.</param>
    public GenericParameterList(IEnumerable<GenericParameter> collection) : base(collection)
    {
    }

    /// <summary>
    /// The names of the type parameters, separated by a comma and a space.
    /// </summary>
    /// <returns>The text 'T, U', or an empty string when the list is empty.</returns>
    public override string ToString()
    {
        if(Count < 1)
            return "";

        var names = new List<string>(Count);
        foreach(var n in this)
        {
            names.Add(n.Name);
        }

        return string.Join(", ", names);
    }
}