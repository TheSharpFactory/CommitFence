using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CF.Analysis.Facts;

/// <summary>
/// Tells where a name is written: whether the language needs a constant there.
/// </summary>
/// <remarks>
/// A constant is needed in an attribute argument, a case label, a constant or relational pattern (the right side of is
/// as well), the label of a goto case, the default value of a parameter, the value of an enum member, the size of a
/// fixed-size buffer and the initializer of a local const. The initializer of a const field is told apart: it needs a
/// constant only when that field does. A name inside nameof or typeof does not need its value.
/// </remarks>
internal static class ConstContext
{
    /// <summary>
    /// The kind of place the name is in. For the initializer of a const field, the variable it initializes is given.
    /// </summary>
    public static ConstContextKind Find(SimpleNameSyntax name, SemanticModel model, CancellationToken cancellation, out VariableDeclaratorSyntax variable)
    {
        variable = null;
        SyntaxNode child = name;

        foreach(var ancestor in name.Ancestors())
        {
            if(IsNameOfOrTypeOf(ancestor, model, cancellation))
                return ConstContextKind.None;

            if(IsNeededPlace(ancestor, child))
                return ConstContextKind.Needed;

            if(ancestor is VariableDeclaratorSyntax declarator && IsConstFieldInitializer(declarator, child))
            {
                variable = declarator;
                return ConstContextKind.Initializer;
            }

            child = ancestor;
        }

        return ConstContextKind.None;
    }

    private static bool IsNameOfOrTypeOf(SyntaxNode node, SemanticModel model, CancellationToken cancellation)
    {
        if(node is TypeOfExpressionSyntax)
            return true;

        return node is InvocationExpressionSyntax invocation && model.GetOperation(invocation, cancellation) is INameOfOperation;
    }

    private static bool IsNeededPlace(SyntaxNode ancestor, SyntaxNode child)
    {
        if(ancestor is AttributeArgumentSyntax || ancestor is CaseSwitchLabelSyntax || ancestor is ConstantPatternSyntax || ancestor is RelationalPatternSyntax || ancestor is EnumMemberDeclarationSyntax)
            return true;

        if(ancestor is GotoStatementSyntax jump)
            return jump.IsKind(SyntaxKind.GotoCaseStatement);

        if(ancestor is BinaryExpressionSyntax comparison)
            return comparison.IsKind(SyntaxKind.IsExpression) && comparison.Right == child;

        if(ancestor is EqualsValueClauseSyntax value)
            return value.Parent is ParameterSyntax || IsLocalConstInitializer(value);

        if(ancestor is BracketedArgumentListSyntax size)
            return size.Parent is VariableDeclaratorSyntax;

        return false;
    }

    private static bool IsConstFieldInitializer(VariableDeclaratorSyntax declarator, SyntaxNode child)
    {
        if(declarator.Initializer != child || declarator.Parent == null)
            return false;

        return declarator.Parent.Parent is FieldDeclarationSyntax field && field.Modifiers.Any(SyntaxKind.ConstKeyword);
    }

    private static bool IsLocalConstInitializer(EqualsValueClauseSyntax value)
    {
        if(value.Parent is VariableDeclaratorSyntax declarator && declarator.Parent != null)
            return declarator.Parent.Parent is LocalDeclarationStatementSyntax local && local.Modifiers.Any(SyntaxKind.ConstKeyword);

        return false;
    }
}