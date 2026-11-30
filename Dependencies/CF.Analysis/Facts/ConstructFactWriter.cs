using System.Globalization;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Facts;

/// <summary>
/// Writes what the compiler knows about two kinds of construct that the syntax reader finds: a comparison with null and
/// a member access written with this.
/// </summary>
/// <remarks>
/// The fact is N or T, file, line, column, and the word. The line and column are where the syntax starts, counted from 1.
/// For a comparison the word says what the other side is (nullable-value, reference, type-parameter or other); for an
/// access it says what the member is (field, property, method, extension-method, event or other).
/// </remarks>
internal static class ConstructFactWriter
{
    /// <summary>The fact of a comparison with null, or nothing when the expression is not one.</summary>
    public static string WriteNullComparison(SemanticModel model, BinaryExpressionSyntax node, CancellationToken cancellation)
    {
        var kind = NullComparisonOperand(model, node, cancellation);

        if(kind == null)
            return null;

        var start = model.SyntaxTree.GetLineSpan(node.Span, cancellation).StartLinePosition;

        return Write("N", model.SyntaxTree.FilePath, start, kind);
    }

    /// <summary>The fact of a member access written with this, or nothing when the access is not one.</summary>
    public static string WriteThisAccess(SemanticModel model, MemberAccessExpressionSyntax node, CancellationToken cancellation)
    {
        var kind = ThisAccessMember(model, node, cancellation);

        if(kind == null)
            return null;

        var start = model.SyntaxTree.GetLineSpan(node.Span, cancellation).StartLinePosition;

        return Write("T", model.SyntaxTree.FilePath, start, kind);
    }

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

    private static string Write(string label, string filePath, LinePosition start, string word)
    {
        return FactText.Join(
            label,
            filePath,
            (start.Line + 1).ToString(CultureInfo.InvariantCulture),
            (start.Character + 1).ToString(CultureInfo.InvariantCulture),
            word);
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