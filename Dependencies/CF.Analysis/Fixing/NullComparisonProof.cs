using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing;

/// <summary>
/// The proof of the plain form of a null comparison: after the fix, the value compared is the same as before, its tokens the same
/// in the same order (but for parentheses the form put round it) and every name in it bound to the same symbol, and it has the
/// same type; HasValue binds to the property of Nullable, and the ! stands in front of it exactly where the comparison said there
/// was no value.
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
        var reason = CheckValue(input, place, operand, value);

        if(reason == null)
            reason = CheckHasValue(input.Fixed.Model, access, line);

        if(reason == null)
            reason = CheckPolarity(comparison, access, line);

        return reason;
    }

    private static string CheckValue(ProofInput input, TakenPlace place, ExpressionSyntax before, ExpressionSyntax after)
    {
        var line = input.Original.LineOf(place.OriginalStart);
        var typeBefore = input.Original.Model.GetTypeInfo(before).Type;
        var typeAfter = input.Fixed.Model.GetTypeInfo(after).Type;

        if(typeAfter == null || typeAfter.TypeKind == TypeKind.Error)
            return RunReasons.CodeChanged("the value compared at line " + line + " cannot be resolved");

        if(!TypeIdentity.AreSame(typeBefore, typeAfter))
            return RunReasons.CodeChanged("the value compared at line " + line + " would have another type");

        var others = DeclaredTokens.ApartFrom(input, place, before.Span);
        var value = Unwrapped(before, after, others);
        var reason = CheckNames(input, before, value, line);

        if(reason != null)
            return reason;

        if(!SameTokens(before, value, others))
            return RunReasons.CodeChanged("the value compared at line " + line + " would mean something else");

        return null;
    }

    // Every name in the value compared binds, after the fix, to the symbol it bound to before; the names are paired in order.
    private static string CheckNames(ProofInput input, ExpressionSyntax before, ExpressionSyntax after, int line)
    {
        var namesBefore = NamesOf(before);
        var namesAfter = NamesOf(after);

        for(var i = 0; i < namesBefore.Count && i < namesAfter.Count; i++)
        {
            var reason = CheckName(input, namesBefore[i], namesAfter[i], line);

            if(reason != null)
                return reason;
        }

        return null;
    }

    private static string CheckName(ProofInput input, SimpleNameSyntax before, SimpleNameSyntax after, int line)
    {
        var symbolBefore = SymbolIdentity.BoundTo(input.Original.Model, before);
        var symbolAfter = SymbolIdentity.BoundTo(input.Fixed.Model, after);

        if(symbolBefore == null && symbolAfter == null)
            return null;

        if(symbolBefore == null || symbolAfter == null)
            return RunReasons.CodeChanged("the name " + RunReasons.Quoted(before.ToString()) + " at line " + line + " cannot be resolved");

        if(!SymbolIdentity.AreSameAt(symbolBefore, symbolAfter, input.Context.Trail))
            return RunReasons.CodeChanged("the name " + RunReasons.Quoted(before.ToString()) + " at line " + line + " would mean something else");

        return null;
    }

    private static List<SimpleNameSyntax> NamesOf(ExpressionSyntax value)
    {
        var names = new List<SimpleNameSyntax>();

        foreach(var node in value.DescendantNodesAndSelf())
        {
            if(node is SimpleNameSyntax name)
                names.Add(name);
        }

        return names;
    }

    // The value after the fix without the parentheses the plain form put round it: taken off while its tokens are not those of the
    // value before.
    private static ExpressionSyntax Unwrapped(ExpressionSyntax before, ExpressionSyntax after, DeclaredTokens others)
    {
        var value = after;

        while(!SameTokens(before, value, others) && value is ParenthesizedExpressionSyntax parenthesised)
        {
            value = parenthesised.Expression;
        }

        return value;
    }

    // The same tokens, in the same order, each of the same kind and text, but for the tokens another place of the run declared it
    // removed from the value before or added to the value after.
    private static bool SameTokens(ExpressionSyntax before, ExpressionSyntax after, DeclaredTokens others)
    {
        var tokensBefore = TokensWithout(before, others.Removed);
        var tokensAfter = TokensWithout(after, others.Added);

        if(tokensBefore.Count != tokensAfter.Count)
            return false;

        for(var i = 0; i < tokensBefore.Count; i++)
        {
            if(tokensBefore[i].RawKind != tokensAfter[i].RawKind || string.CompareOrdinal(tokensBefore[i].Text, tokensAfter[i].Text) != 0)
                return false;
        }

        return true;
    }

    private static List<SyntaxToken> TokensWithout(ExpressionSyntax value, List<string> declared)
    {
        var left = new List<string>(declared);
        var tokens = new List<SyntaxToken>();

        foreach(var token in value.DescendantTokens())
        {
            if(!TakeOut(left, token.Text))
                tokens.Add(token);
        }

        return tokens;
    }

    // One declared token with this text is used up; false when none is left.
    private static bool TakeOut(List<string> declared, string text)
    {
        for(var i = 0; i < declared.Count; i++)
        {
            if(string.CompareOrdinal(declared[i], text) == 0)
            {
                declared.RemoveAt(i);

                return true;
            }
        }

        return false;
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