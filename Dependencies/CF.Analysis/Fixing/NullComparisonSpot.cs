using System.Threading;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// What is written at a place of a null comparison: the comparison, the value compared with null, and the parentheses its plain
/// form needs, or the reason the place cannot be written as HasValue.
/// </summary>
internal sealed class NullComparisonSpot
{
    private NullComparisonSpot(BinaryExpressionSyntax comparison, ExpressionSyntax operand)
    {
        Comparison = comparison;
        Operand = operand;
        IsOnTheLeft = comparison.Left == operand;
        MeansNoValue = comparison.IsKind(SyntaxKind.EqualsExpression);
        NeedsInnerParentheses = !IsEasyToReach(operand);
        NeedsOuterParentheses = MeansNoValue && NeedsParenthesesAround(comparison);
    }

    private NullComparisonSpot(string reason)
    {
        Reason = reason;
    }

    /// <summary>The comparison with null; nothing when there is a reason.</summary>
    public BinaryExpressionSyntax Comparison { get; }

    /// <summary>The value compared with null; nothing when there is a reason.</summary>
    public ExpressionSyntax Operand { get; }

    /// <summary>True when the value stands on the left of the operator.</summary>
    public bool IsOnTheLeft { get; }

    /// <summary>True for == null, which is the absence of a value; false for != null.</summary>
    public bool MeansNoValue { get; }

    /// <summary>True when the value needs parentheses before .HasValue can follow it.</summary>
    public bool NeedsInnerParentheses { get; }

    /// <summary>True when the whole of !x.HasValue needs parentheses where the comparison stands.</summary>
    public bool NeedsOuterParentheses { get; }

    /// <summary>Why the place is left alone, in plain words; nothing when it can be written.</summary>
    public string Reason { get; }

    /// <summary>Whether the place can be written as HasValue.</summary>
    public bool IsOpen
    {
        get
        {
            return Reason == null;
        }
    }

    /// <summary>Reads what is written at the place.</summary>
    /// <param name="place">The place of a null comparison.</param>
    public static NullComparisonSpot Read(Place place)
    {
        var comparison = place.Node as BinaryExpressionSyntax;
        var model = place.Model;

        if(comparison == null || model == null)
            return new NullComparisonSpot(NameReasons.ComparedCannotBeResolved());

        var operand = OperandOf(comparison);

        if(operand == null)
            return new NullComparisonSpot(NameReasons.ComparedCannotBeResolved());

        var reason = ReasonAboutTheValue(model, comparison, operand);

        if(reason == null && ExpressionTrees.IsInside(model, comparison))
            reason = NameReasons.ComparisonInExpressionTree();

        if(reason == null && HoldsAComment(comparison))
            reason = NameReasons.CommentInComparison();

        if(reason != null)
            return new NullComparisonSpot(reason);

        return new NullComparisonSpot(comparison, operand);
    }

    /// <summary>The side of a comparison with null that is not the null literal; nothing when it is not one.</summary>
    /// <param name="comparison">The comparison.</param>
    public static ExpressionSyntax OperandOf(BinaryExpressionSyntax comparison)
    {
        if(!comparison.IsKind(SyntaxKind.EqualsExpression) && !comparison.IsKind(SyntaxKind.NotEqualsExpression))
            return null;

        if(comparison.Left.IsKind(SyntaxKind.NullLiteralExpression))
            return comparison.Right;

        if(comparison.Right.IsKind(SyntaxKind.NullLiteralExpression))
            return comparison.Left;

        return null;
    }

    /// <summary>Whether the type is a nullable value type: Nullable of something.</summary>
    /// <param name="type">The type.</param>
    public static bool IsNullableValue(ITypeSymbol type)
    {
        return type != null && type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
    }

    private static string ReasonAboutTheValue(SemanticModel model, BinaryExpressionSyntax comparison, ExpressionSyntax operand)
    {
        var type = model.GetTypeInfo(operand).Type;

        if(ErrorBinding.IsBoundWithError(type, model, operand.SpanStart, CancellationToken.None))
            return NameReasons.ComparedCannotBeResolved();

        if(!IsNullableValue(type))
            return NameReasons.ComparedIsNotNullableValue();

        if(model.GetSymbolInfo(comparison).Symbol is IMethodSymbol made && made.MethodKind == MethodKind.UserDefinedOperator && TakesNullable(made))
            return NameReasons.ComparisonHasItsOwnOperator();

        return null;
    }

    private static bool TakesNullable(IMethodSymbol method)
    {
        foreach(var parameter in method.Parameters)
        {
            if(IsNullableValue(parameter.Type))
                return true;
        }

        return false;
    }

    // Anything that is not white space or a line ending inside the comparison.
    private static bool HoldsAComment(BinaryExpressionSyntax comparison)
    {
        foreach(var trivia in comparison.DescendantTrivia(comparison.Span))
        {
            if(!trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                return true;
        }

        return false;
    }

    // A name, a member access, a call, an element access or a parenthesised value takes .HasValue after it as it is.
    private static bool IsEasyToReach(ExpressionSyntax operand)
    {
        return operand is IdentifierNameSyntax
            || operand is GenericNameSyntax
            || operand.IsKind(SyntaxKind.SimpleMemberAccessExpression)
            || operand.IsKind(SyntaxKind.PointerMemberAccessExpression)
            || operand is InvocationExpressionSyntax
            || operand is ElementAccessExpressionSyntax
            || operand is ParenthesizedExpressionSyntax;
    }

    /// <summary>
    /// Whether a ! in front of the comparison, as it stands, needs parentheses around the whole: where the expression around it
    /// takes an operand that binds tighter than the equality operators, such as a ! in front, a member access, a call, a cast or
    /// an arithmetic or relational operator. A comparison a parser reads on its own never stands there without parentheses of its
    /// own, so this is the check of a place that was moved.
    /// </summary>
    /// <param name="comparison">The comparison, with the node around it.</param>
    public static bool NeedsParenthesesAround(SyntaxNode comparison)
    {
        var parent = comparison.Parent;

        if(parent is BinaryExpressionSyntax binary)
            return BindsTighterThanEquality(binary, comparison);

        return parent is PrefixUnaryExpressionSyntax
            || parent is PostfixUnaryExpressionSyntax
            || parent is AwaitExpressionSyntax
            || parent is CastExpressionSyntax
            || parent is MemberAccessExpressionSyntax
            || parent is ConditionalAccessExpressionSyntax
            || parent is ElementAccessExpressionSyntax
            || parent is InvocationExpressionSyntax
            || parent is IsPatternExpressionSyntax;
    }

    private static bool BindsTighterThanEquality(BinaryExpressionSyntax binary, SyntaxNode comparison)
    {
        if(binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression))
            return binary.Right == comparison;

        return binary.IsKind(SyntaxKind.LessThanExpression)
            || binary.IsKind(SyntaxKind.LessThanOrEqualExpression)
            || binary.IsKind(SyntaxKind.GreaterThanExpression)
            || binary.IsKind(SyntaxKind.GreaterThanOrEqualExpression)
            || binary.IsKind(SyntaxKind.IsExpression)
            || binary.IsKind(SyntaxKind.AsExpression)
            || binary.IsKind(SyntaxKind.LeftShiftExpression)
            || binary.IsKind(SyntaxKind.RightShiftExpression)
            || binary.IsKind(SyntaxKind.AddExpression)
            || binary.IsKind(SyntaxKind.SubtractExpression)
            || binary.IsKind(SyntaxKind.MultiplyExpression)
            || binary.IsKind(SyntaxKind.DivideExpression)
            || binary.IsKind(SyntaxKind.ModuloExpression);
    }
}