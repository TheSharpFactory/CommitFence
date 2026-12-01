using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Asks the compiler what a member name written alone would mean where it stands after <c>this.</c>: the member, or
/// something that hides it.
/// </summary>
internal static class ThisAccessHiding
{
    /// <summary>
    /// The reason the name alone would not mean the member, in plain words; nothing when it would.
    /// </summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="access">The member access written with this.</param>
    /// <param name="member">The member the access binds to.</param>
    public static string ReasonAlone(SemanticModel model, MemberAccessExpressionSyntax access, ISymbol member)
    {
        var name = access.Name.Identifier.Text;

        if(member is IMethodSymbol method && method.ReducedFrom != null)
            return NameReasons.ExtensionNeedsThis(name);

        var found = model.LookupSymbols(access.SpanStart, null, name, false);
        var isFound = false;

        foreach(var symbol in found)
        {
            if(SymbolEqualityComparer.Default.Equals(symbol.OriginalDefinition, member.OriginalDefinition))
            {
                isFound = true;
                continue;
            }

            return NameReasons.AloneWouldMean(name, KindWord(symbol));
        }

        if(!isFound)
            return NameReasons.AloneWouldNotMeanTheMember(name);

        return null;
    }

    private static string KindWord(ISymbol symbol)
    {
        if(symbol.Kind == SymbolKind.Parameter)
            return "parameter";

        if(symbol.Kind == SymbolKind.Local)
            return "local";

        if(symbol.Kind == SymbolKind.RangeVariable)
            return "range variable";

        if(symbol.Kind == SymbolKind.TypeParameter)
            return "type parameter";

        if(symbol is IMethodSymbol method && method.MethodKind == MethodKind.LocalFunction)
            return "local function";

        if(symbol.Kind == SymbolKind.NamedType)
            return "type";

        return "other member";
    }
}