using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the plain form of a null comparison: after the fix, the value compared binds to the same symbol when it is a
/// name and has the same type as before, HasValue binds to the property of Nullable, and the ! stands in front of it exactly
/// where the comparison said there was no value.
/// </summary>
internal static class NullComparisonProof
{
    private static string HasValueName { get; } = "HasValue";

    /// <summary>The reason the fixed text does not pass, or nothing when it does.</summary>
    /// <param name="input">The two texts and what the passes did.</param>
    /// <param name="place">The place the plain form wrote.</param>
    public static string Check(ProofInput input, TakenPlace place)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var comparison = ComparisonAt(input.Original, place.OriginalStart);

        if(comparison == null)
            return RunReasons.CodeChanged("the comparison at line " + line + " cannot be found again");

        var operand = NullComparisonSpot.OperandOf(comparison);
        var start = input.Context.Trail.ToNow(operand.SpanStart);
        var access = HasValueAt(input.Fixed.Tree.GetRoot(), start);

        if(access == null)
            return RunReasons.CodeChanged("the comparison at line " + line + " cannot be found again");

        var value = ValueOf(access, start);
        var reason = CheckValue(input, operand, value, line);

        if(reason == null)
            reason = CheckHasValue(input.Fixed.Model, access, line);

        if(reason == null)
            reason = CheckPolarity(comparison, access, line);

        return reason;
    }

    private static string CheckValue(ProofInput input, ExpressionSyntax before, ExpressionSyntax after, int line)
    {
        var typeBefore = input.Original.Model.GetTypeInfo(before).Type;
        var typeAfter = input.Fixed.Model.GetTypeInfo(after).Type;

        if(typeAfter == null || typeAfter.TypeKind == TypeKind.Error)
            return RunReasons.CodeChanged("the value compared at line " + line + " cannot be resolved");

        if(!TypeIdentity.AreSame(typeBefore, typeAfter))
            return RunReasons.CodeChanged("the value compared at line " + line + " would have another type");

        var nameBefore = NameOf(before);
        var nameAfter = NameOf(after);

        if(nameBefore == null)
            return null;

        if(nameAfter == null)
            return RunReasons.CodeChanged("the value compared at line " + line + " would mean something else");

        var symbolBefore = SymbolIdentity.BoundTo(input.Original.Model, nameBefore);
        var symbolAfter = SymbolIdentity.BoundTo(input.Fixed.Model, nameAfter);

        if(symbolBefore == null || symbolAfter == null)
            return RunReasons.CodeChanged("the name " + RunReasons.Quoted(nameBefore.ToString()) + " at line " + line + " cannot be resolved");

        if(!SymbolIdentity.AreSameAt(symbolBefore, symbolAfter, input.Context.Trail))
            return RunReasons.CodeChanged("the name " + RunReasons.Quoted(nameBefore.ToString()) + " at line " + line + " would mean something else");

        return null;
    }

    private static string CheckHasValue(SemanticModel model, MemberAccessExpressionSyntax access, int line)
    {
        var symbol = model.GetSymbolInfo(access.Name).Symbol as IPropertySymbol;

        if(symbol == null || !NullComparisonSpot.IsNullableValue(symbol.ContainingType))
            return RunReasons.CodeChanged("HasValue at line " + line + " is not the property of Nullable");

        return null;
    }

    private static string CheckPolarity(BinaryExpressionSyntax comparison, MemberAccessExpressionSyntax access, int line)
    {
        var isNegated = access.Parent is PrefixUnaryExpressionSyntax prefix && prefix.IsKind(SyntaxKind.LogicalNotExpression);

        if(isNegated != comparison.IsKind(SyntaxKind.EqualsExpression))
            return RunReasons.CodeChanged("the comparison at line " + line + " would say the opposite");

        return null;
    }

    // The comparison that starts where the place starts and compares a nullable value, the innermost first.
    private static BinaryExpressionSyntax ComparisonAt(FixWalk walk, int start)
    {
        var token = TokenAt(walk.Tree.GetRoot(), start);

        if(token.IsKind(SyntaxKind.None))
            return null;

        foreach(var node in token.Parent.AncestorsAndSelf())
        {
            if(node.SpanStart != start)
                break;

            if(node is BinaryExpressionSyntax binary && IsNullableComparison(walk.Model, binary))
                return binary;
        }

        return null;
    }

    private static bool IsNullableComparison(SemanticModel model, BinaryExpressionSyntax binary)
    {
        var operand = NullComparisonSpot.OperandOf(binary);

        return operand != null && NullComparisonSpot.IsNullableValue(model.GetTypeInfo(operand).Type);
    }

    // The outermost .HasValue whose value starts where the compared value starts: a value that is itself a HasValue is inside it.
    private static MemberAccessExpressionSyntax HasValueAt(SyntaxNode root, int start)
    {
        var token = TokenAt(root, start);
        var found = (MemberAccessExpressionSyntax)null;

        if(token.IsKind(SyntaxKind.None))
            return null;

        foreach(var node in token.Parent.AncestorsAndSelf())
        {
            if(node is MemberAccessExpressionSyntax access && IsHasValueOf(access, start))
                found = access;
        }

        return found;
    }

    private static bool IsHasValueOf(MemberAccessExpressionSyntax access, int start)
    {
        if(!access.IsKind(SyntaxKind.SimpleMemberAccessExpression) || string.CompareOrdinal(access.Name.Identifier.Text, HasValueName) != 0)
            return false;

        if(access.Expression.SpanStart == start)
            return true;

        return access.Expression is ParenthesizedExpressionSyntax parenthesised && parenthesised.Expression.SpanStart == start;
    }

    // The value as the plain form has it: the parentheses it added around a value that had none are not part of it.
    private static ExpressionSyntax ValueOf(MemberAccessExpressionSyntax access, int start)
    {
        if(access.Expression.SpanStart == start)
            return access.Expression;

        return ((ParenthesizedExpressionSyntax)access.Expression).Expression;
    }

    // The name that says what the value is: the name itself, or the last name of a member access.
    private static SyntaxNode NameOf(ExpressionSyntax value)
    {
        if(value is IdentifierNameSyntax)
            return value;

        if(value is MemberAccessExpressionSyntax access && access.IsKind(SyntaxKind.SimpleMemberAccessExpression))
            return access.Name;

        return null;
    }

    private static SyntaxToken TokenAt(SyntaxNode root, int position)
    {
        if(position < 0 || position >= root.FullSpan.End)
            return default;

        var token = root.FindToken(position);

        if(token.SpanStart != position)
            return default;

        return token;
    }
}