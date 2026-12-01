using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells which type a symbol is by how it is written in full, so a type of the original text and a type of the fixed text, which
/// the compiler read as two separate compilations, can be told to be the same one.
/// </summary>
internal static class TypeIdentity
{
    /// <summary>The type written in full, with every namespace and containing type; nothing when there is no type.</summary>
    /// <param name="type">The type.</param>
    public static string Of(ITypeSymbol type)
    {
        if(type == null)
            return null;

        return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    /// <summary>Whether both types are there and are the same one.</summary>
    /// <param name="before">The type in the original text.</param>
    /// <param name="after">The type in the fixed text.</param>
    public static bool AreSame(ITypeSymbol before, ITypeSymbol after)
    {
        if(before == null || after == null)
            return false;

        return string.CompareOrdinal(Of(before), Of(after)) == 0;
    }
}