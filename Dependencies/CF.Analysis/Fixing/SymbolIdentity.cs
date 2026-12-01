using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// Tells whether two symbols are the same one: both there, of the same kind, and given the same documentation id.
/// </summary>
internal static class SymbolIdentity
{
    /// <summary>What a name or an expression binds to; nothing when it does not resolve to one symbol.</summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="expression">The expression.</param>
    public static ISymbol BoundTo(SemanticModel model, SyntaxNode expression)
    {
        if(model == null || expression == null)
            return null;

        return model.GetSymbolInfo(expression).Symbol;
    }

    /// <summary>
    /// Whether both symbols are there, of the same kind and with the same documentation id. A local, a parameter or anything
    /// the compiler gives no id is never the same.
    /// </summary>
    /// <param name="before">The symbol before.</param>
    /// <param name="after">The symbol after.</param>
    public static bool AreSame(ISymbol before, ISymbol after)
    {
        if(before == null || after == null || before.Kind != after.Kind)
            return false;

        var id = before.GetDocumentationCommentId();

        return id != null && string.CompareOrdinal(id, after.GetDocumentationCommentId()) == 0;
    }

    /// <summary>
    /// Whether both symbols are the same one when a local, a parameter, a range variable, a label, a type parameter or a local
    /// function counts as the same if it is declared at the same place: the place in the original text, moved to the fixed text
    /// by what the passes changed, is where the other is declared. Any other symbol is the same when it has the same kind, the
    /// same documentation id and is written the same way; one the compiler gives no id (a member of an anonymous type, an
    /// array) is the same when it is written the same way.
    /// </summary>
    /// <param name="before">The symbol in the original text.</param>
    /// <param name="after">The symbol in the fixed text.</param>
    /// <param name="trail">How the positions of the original text moved to the fixed text.</param>
    public static bool AreSameAt(ISymbol before, ISymbol after, PositionTrail trail)
    {
        if(before == null || after == null || before.Kind != after.Kind)
            return false;

        if(IsDeclaredInTheText(before))
            return IsDeclaredInTheText(after) && trail.ToNow(before.Locations[0].SourceSpan.Start) == after.Locations[0].SourceSpan.Start;

        var id = before.GetDocumentationCommentId();

        if(id != null && string.CompareOrdinal(id, after.GetDocumentationCommentId()) != 0)
            return false;

        return string.CompareOrdinal(WrittenOut(before), WrittenOut(after)) == 0;
    }

    private static bool IsDeclaredInTheText(ISymbol symbol)
    {
        if(symbol.Locations.Length == 0 || !symbol.Locations[0].IsInSource)
            return false;

        if(symbol is IMethodSymbol method)
            return method.MethodKind == MethodKind.LocalFunction || method.MethodKind == MethodKind.AnonymousFunction;

        return symbol.Kind == SymbolKind.Local
            || symbol.Kind == SymbolKind.Parameter
            || symbol.Kind == SymbolKind.RangeVariable
            || symbol.Kind == SymbolKind.Label
            || symbol.Kind == SymbolKind.TypeParameter;
    }

    private static string WrittenOut(ISymbol symbol)
    {
        if(symbol is IMethodSymbol method && method.ReducedFrom != null)
            return method.ReducedFrom.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);

        return symbol.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }
}