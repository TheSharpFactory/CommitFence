using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Checks the variable of a "foreach", which gets its type from the elements and never has an apparent one.
/// </summary>
internal static class VariableIteration
{
    /// <summary>
    /// Checks the variable of one loop, "await" and "ref" included. One that is "scoped" is left alone.
    /// </summary>
    /// <param name="node">The loop.</param>
    /// <param name="model">The model of the file.</param>
    /// <param name="checks">What the variables of the file are told by.</param>
    public static void Check(ForEachStatementSyntax node, SemanticModel model, VariableDeclarations checks)
    {
        var type = node.Type is RefTypeSyntax reference ? reference.Type : node.Type;

        if(!checks.CanChange(type) || !(model.GetDeclaredSymbol(node) is ILocalSymbol local))
            return;

        var reach = HeaderOf(node);

        if(type.IsVar)
        {
            checks.AskForType(type, local.Type, node.Expression, reach);

            return;
        }

        var option = checks.OptionFor(local.Type, StylePreference.ImplicitType);

        if(option == null)
            return;

        var info = model.GetForEachStatementInfo(node);
        var isKept = (bool?)null;

        if(!checks.IsOpen(node.Expression))
            isKept = checks.IsGiven(local.Type, info.ElementType, info.ElementConversion.IsIdentity, type.SpanStart);

        // another file can give the elements another type, which "var" would take over
        if(isKept.HasValue && isKept.Value && !checks.IsPartClosed(type, node.Expression))
            isKept = null;

        checks.Ask(option, type, isKept, reach);
    }

    /// <summary>
    /// The part of a loop a change has to touch for a finding to be about it: up to the closing parenthesis, not the body.
    /// </summary>
    public static TextSpan HeaderOf(CommonForEachStatementSyntax loop)
    {
        return TextSpan.FromBounds(loop.SpanStart, loop.CloseParenToken.Span.End);
    }
}