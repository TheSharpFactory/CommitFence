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
}