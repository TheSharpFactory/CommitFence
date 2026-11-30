using System.Threading;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Facts;

/// <summary>
/// Tells what a declaration is, as the compiler knows it: its declared access and the declared access of the type it is
/// declared in.
/// </summary>
internal static class DeclarationFactWriter
{
    /// <summary>The declared access of a declaration and of the type that holds it, or nothing when the compiler has no symbol for it.</summary>
    public static DeclaredAccess AccessOf(SemanticModel model, SyntaxNode node, CancellationToken cancellation)
    {
        var symbol = model.GetDeclaredSymbol(node, cancellation);

        if(symbol == null)
            return null;

        return AccessOf(symbol);
    }

    private static DeclaredAccess AccessOf(ISymbol symbol)
    {
        return new DeclaredAccess(SymbolText.Access(symbol.DeclaredAccessibility), ContainerAccess(symbol));
    }

    private static string ContainerAccess(ISymbol symbol)
    {
        if(symbol is INamedTypeSymbol || symbol.ContainingType == null)
            return "none";

        return SymbolText.Access(symbol.ContainingType.DeclaredAccessibility);
    }
}