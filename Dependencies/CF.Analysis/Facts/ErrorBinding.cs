using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Facts;

/// <summary>
/// Tells a type or symbol that the semantic model bound with an error from one that resolved: such a thing gives no answer, as
/// a name that does not resolve at all gives none.
/// </summary>
/// <remarks>
/// A name can be bound with an error and still come back as a type that is not an error type. A generic type written without
/// its type arguments, such as Comparison when the enum of that name is declared in a file the compiler does not see and
/// System is imported, comes back as the generic type itself (System.Comparison of its own type parameter), with the reason
/// WrongArity for the name. Inside its own declaration that same symbol is the right answer, so a generic type counts as
/// written without arguments only where the position is outside the outermost generic type that holds it.
/// </remarks>
internal static class ErrorBinding
{
    /// <summary>
    /// Whether the symbol is missing, is an error type, is a type that holds one at any depth (type argument, array element,
    /// pointed-at type, containing type) or is a generic type written without its arguments, or whether it is a member or a
    /// method whose containing type or type arguments are.
    /// </summary>
    public static bool IsBoundWithError(ISymbol symbol, SemanticModel model, int position, CancellationToken cancellation)
    {
        if(symbol == null)
            return true;

        if(symbol is ITypeSymbol type)
            return IsTypeBoundWithError(type, model, position, cancellation);

        if(symbol is IMethodSymbol method && TypesBoundWithError(method.TypeArguments, model, position, cancellation))
            return true;

        if(symbol.ContainingType == null)
            return false;

        return IsTypeBoundWithError(symbol.ContainingType, model, position, cancellation);
    }

    /// <summary>
    /// Whether the symbol is a generic type written without its type arguments, or a member of one, at this position. Its own
    /// type arguments are not looked at: each is a use of its own.
    /// </summary>
    public static bool IsGenericWithoutArguments(ISymbol symbol, SemanticModel model, int position, CancellationToken cancellation)
    {
        if(symbol is INamedTypeSymbol named)
            return IsDefinitionOutsideItsDeclaration(named, model, position, cancellation);

        if(symbol == null || symbol.ContainingType == null)
            return false;

        return IsDefinitionOutsideItsDeclaration(symbol.ContainingType, model, position, cancellation);
    }

    private static bool IsTypeBoundWithError(ITypeSymbol type, SemanticModel model, int position, CancellationToken cancellation)
    {
        if(type == null || type.TypeKind == TypeKind.Error)
            return true;

        if(type is IArrayTypeSymbol array)
            return IsTypeBoundWithError(array.ElementType, model, position, cancellation);

        if(type is IPointerTypeSymbol pointer)
            return IsTypeBoundWithError(pointer.PointedAtType, model, position, cancellation);

        if(!(type is INamedTypeSymbol named))
            return false;

        if(IsDefinitionOutsideItsDeclaration(named, model, position, cancellation))
            return true;

        if(TypesBoundWithError(named.TypeArguments, model, position, cancellation))
            return true;

        return named.ContainingType != null && IsTypeBoundWithError(named.ContainingType, model, position, cancellation);
    }

    private static bool TypesBoundWithError(IEnumerable<ITypeSymbol> types, SemanticModel model, int position, CancellationToken cancellation)
    {
        foreach(var type in types)
        {
            if(IsTypeBoundWithError(type, model, position, cancellation))
                return true;
        }

        return false;
    }

    private static bool IsDefinitionOutsideItsDeclaration(INamedTypeSymbol type, SemanticModel model, int position, CancellationToken cancellation)
    {
        if(!type.IsDefinition)
            return false;

        var outermost = (INamedTypeSymbol)null;

        for(var current = type; current != null; current = current.ContainingType)
        {
            if(current.Arity > 0)
                outermost = current;
        }

        if(outermost == null)
            return false;

        return !IsInside(outermost, model, position, cancellation);
    }

    private static bool IsInside(INamedTypeSymbol type, SemanticModel model, int position, CancellationToken cancellation)
    {
        for(var symbol = model.GetEnclosingSymbol(position, cancellation); symbol != null; symbol = symbol.ContainingSymbol)
        {
            if(SymbolEqualityComparer.Default.Equals(symbol, type))
                return true;
        }

        return false;
    }
}