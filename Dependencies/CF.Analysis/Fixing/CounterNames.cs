using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// Asks what a name would mean where a loop counter is named: whether it can be written there, and whether the loop already uses
/// it for something else.
/// </summary>
internal static class CounterNames
{
    /// <summary>Whether the text can be the name of a variable: an identifier that is neither a keyword nor a contextual keyword.</summary>
    /// <param name="text">The text.</param>
    public static bool IsWritable(string text)
    {
        if(string.IsNullOrEmpty(text) || !SyntaxFacts.IsValidIdentifier(text))
            return false;

        return SyntaxFacts.GetKeywordKind(text) == SyntaxKind.None && SyntaxFacts.GetContextualKeywordKind(text) == SyntaxKind.None;
    }

    /// <summary>
    /// The reason the loop cannot have a counter of this name, in plain words; nothing when the name is free: no symbol of that
    /// name is visible where the loop starts, the loop declares none, and no name in it that binds to nothing is spelled so.
    /// </summary>
    /// <param name="model">What the compiler says of the text.</param>
    /// <param name="loop">The loop.</param>
    /// <param name="name">The name.</param>
    public static string ReasonTaken(SemanticModel model, ForStatementSyntax loop, string name)
    {
        if(model.LookupSymbols(loop.SpanStart, null, name, false).Length > 0)
            return NameReasons.CounterNameTaken(name);

        foreach(var token in loop.DescendantTokens())
        {
            if(!token.IsKind(SyntaxKind.IdentifierToken) || string.CompareOrdinal(token.ValueText, name) != 0)
                continue;

            if(IsTakingTheName(model, token))
                return NameReasons.CounterNameTaken(name);
        }

        return null;
    }

    /// <summary>
    /// Whether the name stands on its own as a value or a type: it is not the right part of a qualification, the name of an
    /// argument, a member of an initializer or a name being given to something.
    /// </summary>
    /// <param name="name">The name.</param>
    public static bool IsPlainName(IdentifierNameSyntax name)
    {
        var parent = name.Parent;

        if(parent is MemberAccessExpressionSyntax access && access.Name == name)
            return false;

        if(parent is QualifiedNameSyntax qualified && qualified.Right == name)
            return false;

        if(parent is AliasQualifiedNameSyntax || parent is MemberBindingExpressionSyntax || parent is NameColonSyntax || parent is NameEqualsSyntax)
            return false;

        if(parent is AssignmentExpressionSyntax assignment && assignment.Left == name && assignment.Parent.IsKind(SyntaxKind.ObjectInitializerExpression))
            return false;

        return true;
    }

    // A declaration of the name, or a name spelled like it that binds to nothing and would bind to the counter.
    private static bool IsTakingTheName(SemanticModel model, SyntaxToken token)
    {
        if(!(token.Parent is IdentifierNameSyntax name))
            return true;

        return IsPlainName(name) && model.GetSymbolInfo(name).Symbol == null;
    }
}