using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>
/// Tells what the compiler knows about two kinds of construct that the syntax reader finds: a comparison with null and
/// a member access written with this.
/// </summary>
/// <remarks>
/// For a comparison the answer says what the other side is (nullable-value, reference, type-parameter or other); for an
/// access it says what the member is (field, property, method, extension-method, event or other).
/// </remarks>
internal static class ConstructFactWriter
{
    /// <summary>
    /// What the other side of a comparison with null is; nothing when the expression is not one, and nothing when the type of
    /// the other side does not resolve or was bound with an error.
    /// </summary>
    public static string NullComparisonOperand(SemanticModel model, BinaryExpressionSyntax node, CancellationToken cancellation)
    {
        if(!node.IsKind(SyntaxKind.EqualsExpression) && !node.IsKind(SyntaxKind.NotEqualsExpression))
            return null;

        var leftIsNull = node.Left.IsKind(SyntaxKind.NullLiteralExpression);

        if(!leftIsNull && !node.Right.IsKind(SyntaxKind.NullLiteralExpression))
            return null;

        var other = leftIsNull ? node.Right : node.Left;
        var type = model.GetTypeInfo(other, cancellation).Type;

        if(ErrorBinding.IsBoundWithError(type, model, other.SpanStart, cancellation))
            return null;

        return OperandKind(type);
    }

    /// <summary>
    /// What the member reached through this is; nothing when the access is not written with this, and nothing when the member
    /// does not resolve or was bound with an error (such as an extension method of a package).
    /// </summary>
    public static string ThisAccessMember(SemanticModel model, MemberAccessExpressionSyntax node, CancellationToken cancellation)
    {
        if(!node.Expression.IsKind(SyntaxKind.ThisExpression))
            return null;

        var symbol = model.GetSymbolInfo(node.Name, cancellation).Symbol;

        if(ErrorBinding.IsBoundWithError(symbol, model, node.Name.SpanStart, cancellation))
            return null;

        return MemberKind(symbol);
    }

    private static string OperandKind(ITypeSymbol type)
    {
        if(type == null || type.TypeKind == TypeKind.Error)
            return null;

        if(type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            return "nullable-value";

        if(type.TypeKind == TypeKind.TypeParameter)
            return "type-parameter";

        return type.IsReferenceType ? "reference" : "other";
    }

    private static string MemberKind(ISymbol symbol)
    {
        if(symbol == null)
            return null;

        // a reduced extension method is a method too: it is told apart first
        if(symbol is IMethodSymbol method)
            return method.IsExtensionMethod ? "extension-method" : "method";

        if(symbol is IFieldSymbol)
            return "field";

        if(symbol is IPropertySymbol)
            return "property";

        if(symbol is IEventSymbol)
            return "event";

        return "other";
    }
}