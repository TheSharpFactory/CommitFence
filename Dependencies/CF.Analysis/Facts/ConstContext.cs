using System;
using System.Globalization;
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
/// fixed-size buffer, the alignment in an interpolated string and the initializer of a local const. One is needed as well
/// where the name, or a constant expression it is part of, converts to a type that a value of its own type does not
/// convert to: an int constant to a byte, or a zero to an enum. The initializer of a const field is told apart: unless it
/// converts that way, it needs a constant only when that field does. A name inside nameof or typeof does not need its value.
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
        var isConstant = true;

        foreach(var ancestor in name.AncestorsAndSelf())
        {
            if(IsNameOfOrTypeOf(ancestor, model, cancellation))
                return ConstContextKind.None;

            if(IsNeededPlace(ancestor, child))
                return ConstContextKind.Needed;

            // past the largest constant expression around the name, what converts is no longer the constant
            if(isConstant && ancestor is ExpressionSyntax expression)
            {
                isConstant = model.GetConstantValue(expression, cancellation).HasValue;

                if(isConstant && IsConvertedAsConstant(expression, model, cancellation))
                    return ConstContextKind.Needed;
            }

            if(ancestor is VariableDeclaratorSyntax declarator && IsConstFieldInitializer(declarator, child))
            {
                variable = declarator;
                return ConstContextKind.Initializer;
            }

            child = ancestor;
        }

        return ConstContextKind.None;
    }

    /// <summary>
    /// Whether the name, or a constant expression it is part of, may need to be a constant because of something the code that
    /// is read does not declare: what it goes to, such as the parameter of a method of another file, or its own value, when
    /// that is made from a constant of another file and only a value that fits converts.
    /// </summary>
    /// <remarks>
    /// This is asked only of a value that can convert because it is a constant. A text, for one, converts to the same types
    /// whether it is a constant or not.
    /// </remarks>
    public static bool IsNeedUnseen(SimpleNameSyntax name, SemanticModel model, CancellationToken cancellation)
    {
        var isValueSeen = model.GetConstantValue(name, cancellation).HasValue;
        var type = (ITypeSymbol)null;
        SyntaxNode child = name;

        for(var node = (SyntaxNode)name; node is ExpressionSyntax expression; node = node.Parent)
        {
            var constant = model.GetConstantValue(expression, cancellation);

            // together with a constant of another file, a constant that is seen makes one of unseen value
            if(!constant.HasValue && (expression is BinaryExpressionSyntax || expression is ConditionalExpressionSyntax))
                isValueSeen = false;

            if(!constant.HasValue && (isValueSeen || !CanStayConstant(expression, child, model, cancellation)))
                return false;

            child = expression;

            var info = model.GetTypeInfo(expression, cancellation);

            // the compiler gives no type to some sums of an unseen value, and the type of the part inside it stands for it
            if(isValueSeen || !IsUnseen(info.Type))
                type = info.Type;

            if(!CanConvertAsConstant(type, constant))
                continue;

            if(IsUnseen(info.ConvertedType) || IsGivenToUnseen(expression, model, cancellation))
                return true;

            if(!isValueSeen && IsConvertedByValue(expression, type, model, cancellation))
                return true;
        }

        return false;
    }

    // whether an expression around a constant of unseen value is a constant too, as far as the code that is read tells
    private static bool CanStayConstant(ExpressionSyntax expression, SyntaxNode child, SemanticModel model, CancellationToken cancellation)
    {
        if(expression == child || expression is ParenthesizedExpressionSyntax || expression is CastExpressionSyntax || expression is PrefixUnaryExpressionSyntax)
            return true;

        if(expression is MemberAccessExpressionSyntax access)
            return access.Name == child;

        if(!(expression is BinaryExpressionSyntax) && !(expression is ConditionalExpressionSyntax))
            return false;

        // a sum is a constant only when both sides are, and a conditional only when its condition and both branches are
        foreach(var part in expression.ChildNodes())
        {
            if(part != child && !CanBeConstant(part, model, cancellation))
                return false;
        }

        return true;
    }

    private static bool CanBeConstant(SyntaxNode part, SemanticModel model, CancellationToken cancellation)
    {
        if(model.GetConstantValue(part, cancellation).HasValue)
            return true;

        foreach(var node in part.DescendantNodesAndSelf())
        {
            if(node is InvocationExpressionSyntax || node is ElementAccessExpressionSyntax)
                return false;

            if(node is SimpleNameSyntax name && IsVariable(model.GetSymbolInfo(name, cancellation).Symbol))
                return false;
        }

        return true;
    }

    private static bool IsVariable(ISymbol symbol)
    {
        if(symbol is IFieldSymbol field)
            return !field.IsConst;

        if(symbol is ILocalSymbol local)
            return !local.IsConst;

        return symbol is IParameterSymbol || symbol is IPropertySymbol || symbol is IMethodSymbol;
    }

    // whether a constant of unseen value goes to, is added to or stands beside something its own type does not convert to
    private static bool IsConvertedByValue(ExpressionSyntax expression, ITypeSymbol type, SemanticModel model, CancellationToken cancellation)
    {
        var target = model.GetTypeInfo(expression, cancellation).ConvertedType;

        if(target != null && !IsConvertible(type, target, model))
            return true;

        if(expression.Parent is AssignmentExpressionSyntax assignment && assignment.Right == expression && !IsShift(assignment))
        {
            var changed = model.GetTypeInfo(assignment.Left, cancellation).Type;

            return IsNumberOrEnum(changed) && !IsConvertible(type, changed, model);
        }

        var side = OtherSide(expression);

        if(side == null)
            return false;

        var other = model.GetTypeInfo(side, cancellation).Type;

        return IsNumberOrEnum(other) && !IsConvertible(type, other, model) && !IsConvertible(other, type, model);
    }

    private static bool IsConvertible(ITypeSymbol from, ITypeSymbol to, SemanticModel model)
    {
        return model.Compilation.ClassifyConversion(from, to).IsImplicit;
    }

    // an int or a long constant converts to a narrower or an unsigned type, and a zero of any numeric type to an enum
    private static bool CanConvertAsConstant(ITypeSymbol type, Optional<object> constant)
    {
        if(!IsNumber(type))
            return false;

        if(type.SpecialType == SpecialType.System_Int32 || type.SpecialType == SpecialType.System_Int64)
            return true;

        return !constant.HasValue || Convert.ToDouble(constant.Value, CultureInfo.InvariantCulture) == 0;
    }

    // the numeric types stand together, from sbyte to double
    private static bool IsNumber(ITypeSymbol type)
    {
        return type != null && type.SpecialType >= SpecialType.System_SByte && type.SpecialType <= SpecialType.System_Double;
    }

    private static bool IsNumberOrEnum(ITypeSymbol type)
    {
        return IsNumber(type) || (type != null && type.TypeKind == TypeKind.Enum);
    }

    private static bool IsGivenToUnseen(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation)
    {
        if(expression.Parent is ArgumentSyntax argument)
            return argument.Parent is BaseArgumentListSyntax list && IsUnseenCall(list.Parent, model, cancellation);

        if(expression.Parent is AssignmentExpressionSyntax assignment)
            return assignment.Right == expression && !IsShift(assignment) && IsUnseenMember(assignment.Left, model, cancellation);

        if(expression.Parent is LambdaExpressionSyntax lambda)
            return IsUnseenResult(lambda, model, cancellation);

        // the compiler gives an expression body no conversion to a type it does not know, as it does a return statement
        if(expression.Parent is ArrowExpressionClauseSyntax body)
            return IsUnseen(ReturnedType(model.GetDeclaredSymbol(body.Parent, cancellation)));

        var other = OtherSide(expression);

        return other != null && IsUnseen(model.GetTypeInfo(other, cancellation).Type);
    }

    // the operand, or the branch of a conditional, that settles a common type together with the expression
    private static ExpressionSyntax OtherSide(ExpressionSyntax expression)
    {
        if(expression.Parent is BinaryExpressionSyntax binary && !IsShift(binary))
            return binary.Left == expression ? binary.Right : binary.Left;

        if(expression.Parent is ConditionalExpressionSyntax conditional && conditional.Condition != expression)
            return conditional.WhenTrue == expression ? conditional.WhenFalse : conditional.WhenTrue;

        return null;
    }

    // a lambda given to a method that is not declared has no delegate type, so what it has to return is not known either
    private static bool IsUnseenResult(LambdaExpressionSyntax lambda, SemanticModel model, CancellationToken cancellation)
    {
        var target = model.GetTypeInfo(lambda, cancellation).ConvertedType;

        if(target == null || IsUnseen(target))
            return true;

        return model.GetSymbolInfo(lambda, cancellation).Symbol is IMethodSymbol method && IsUnseen(method.ReturnType);
    }

    // a member named in the initializer of an object of an unknown type has no type at all
    private static bool IsUnseenMember(ExpressionSyntax member, SemanticModel model, CancellationToken cancellation)
    {
        var type = model.GetTypeInfo(member, cancellation).Type;

        return type == null || IsUnseen(type);
    }

    private static ITypeSymbol ReturnedType(ISymbol member)
    {
        if(member is IMethodSymbol method)
            return method.ReturnType;

        return member is IPropertySymbol property ? property.Type : null;
    }

    // an element of an array and nameof have no symbol of their own, and both are known
    private static bool IsUnseenCall(SyntaxNode call, SemanticModel model, CancellationToken cancellation)
    {
        if(model.GetSymbolInfo(call, cancellation).Symbol != null)
            return false;

        var operation = model.GetOperation(call, cancellation);

        return !(operation is IArrayElementReferenceOperation) && !(operation is INameOfOperation);
    }

    private static bool IsUnseen(ITypeSymbol type)
    {
        if(type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            type = named.TypeArguments[0];

        return type != null && type.TypeKind == TypeKind.Error;
    }

    private static bool IsNameOfOrTypeOf(SyntaxNode node, SemanticModel model, CancellationToken cancellation)
    {
        if(node is TypeOfExpressionSyntax)
            return true;

        return node is InvocationExpressionSyntax invocation && model.GetOperation(invocation, cancellation) is INameOfOperation;
    }

    private static bool IsNeededPlace(SyntaxNode ancestor, SyntaxNode child)
    {
        if(ancestor is AttributeArgumentSyntax || ancestor is CaseSwitchLabelSyntax || ancestor is ConstantPatternSyntax || ancestor is RelationalPatternSyntax || ancestor is EnumMemberDeclarationSyntax || ancestor is InterpolationAlignmentClauseSyntax)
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

    // whether a constant expression goes to a type that a value of its type, not constant, would not go to by itself
    private static bool IsConvertedAsConstant(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation)
    {
        var info = model.GetTypeInfo(expression, cancellation);

        if(info.Type == null || info.ConvertedType == null)
            return false;

        if(IsAddedAsConstant(expression, info.Type, model, cancellation))
            return true;

        var conversion = model.GetConversion(expression, cancellation);

        if(!conversion.IsImplicit)
            return false;

        // the other conversions, such as a widening, a boxing or one of an interpolated string, do not look at the value
        if(!conversion.IsConstantExpression && !conversion.IsEnumeration && !conversion.IsNullable && !conversion.IsUserDefined)
            return false;

        return !model.Compilation.ClassifyConversion(info.Type, info.ConvertedType).IsImplicit;
    }

    // in total += One the sum is cast back to the type of total, which the language allows only when One converts to it
    private static bool IsAddedAsConstant(ExpressionSyntax expression, ITypeSymbol type, SemanticModel model, CancellationToken cancellation)
    {
        if(!(expression.Parent is AssignmentExpressionSyntax assignment) || assignment.Right != expression || IsShift(assignment))
            return false;

        if(!(model.GetOperation(assignment, cancellation) is ICompoundAssignmentOperation compound) || compound.OperatorMethod != null)
            return false;

        if(compound.GetOutConversion().IsImplicit || compound.Target.Type == null)
            return false;

        return !model.Compilation.ClassifyConversion(type, compound.Target.Type).IsImplicit;
    }

    private static bool IsShift(AssignmentExpressionSyntax assignment)
    {
        return assignment.IsKind(SyntaxKind.LeftShiftAssignmentExpression) || assignment.IsKind(SyntaxKind.RightShiftAssignmentExpression) || assignment.IsKind(SyntaxKind.UnsignedRightShiftAssignmentExpression);
    }

    private static bool IsShift(BinaryExpressionSyntax binary)
    {
        return binary.IsKind(SyntaxKind.LeftShiftExpression) || binary.IsKind(SyntaxKind.RightShiftExpression) || binary.IsKind(SyntaxKind.UnsignedRightShiftExpression);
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