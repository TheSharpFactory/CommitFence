using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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

        var alone = BindWithoutThis(model, access, member);
        var callsDelegate = alone is IMethodSymbol called && called.MethodKind == MethodKind.DelegateInvoke;

        if(alone == null || callsDelegate)
        {
            var hiddenBy = BindInPlace(model, access, NameWithoutReceiver(access.Name));

            if(hiddenBy != null && !SymbolEqualityComparer.Default.Equals(hiddenBy, member))
                return NameReasons.AloneWouldMean(name, KindWord(hiddenBy));
        }

        if(alone == null)
            return NameReasons.AloneWouldNotMeanTheMember(name);

        if(!SymbolEqualityComparer.Default.Equals(alone, member))
            return NameReasons.AloneWouldMean(name, KindWord(alone));

        if(!KeepsTheOuterBinding(model, access))
            return NameReasons.AloneWouldNotMeanTheMember(name);

        return null;
    }

    private static ISymbol BindWithoutThis(SemanticModel model, MemberAccessExpressionSyntax access, ISymbol member)
    {
        if(member is IMethodSymbol && access.Parent is InvocationExpressionSyntax call && call.Expression == access)
            return BindInPlace(model, call, call.WithExpression(access.Name));

        return BindInPlace(model, access, NameWithoutReceiver(access.Name));
    }

    private static SimpleNameSyntax NameWithoutReceiver(SimpleNameSyntax name)
    {
        if(name is GenericNameSyntax generic)
            return SyntaxFactory.GenericName(generic.Identifier, generic.TypeArgumentList);

        return SyntaxFactory.IdentifierName(name.Identifier);
    }

    private static bool KeepsTheOuterBinding(SemanticModel model, MemberAccessExpressionSyntax access)
    {
        if(!(access.Parent is MemberAccessExpressionSyntax outer) || outer.Expression != access)
            return true;

        var replacement = outer.WithExpression(access.Name);

        if(outer.Parent is InvocationExpressionSyntax call && call.Expression == outer)
            return KeepsBinding(model, call, call.WithExpression(replacement));

        return KeepsBinding(model, outer, replacement);
    }

    private static bool KeepsBinding(SemanticModel model, ExpressionSyntax original, ExpressionSyntax replacement)
    {
        var before = model.GetSymbolInfo(original).Symbol;
        var after = BindInPlace(model, original, replacement);

        return SymbolEqualityComparer.Default.Equals(before, after);
    }

    private static ISymbol BindInPlace(SemanticModel model, ExpressionSyntax original, ExpressionSyntax replacement)
    {
        return model.GetSpeculativeSymbolInfo(original.SpanStart, replacement, SpeculativeBindingOption.BindAsExpression).Symbol;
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